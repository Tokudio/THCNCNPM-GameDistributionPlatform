import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidatorFn, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { Subject, catchError, combineLatest, finalize, forkJoin, of, startWith, switchMap } from 'rxjs';
import { AdminGameService } from '../admin-game.service';
import { catalogError } from '../catalog-http';
import { AdminGamePackageInfo, Category, GameDetails, GameInput, GameMediaInput, GameStatus, MediaType, gameStatusLabels } from '../catalog.models';
import { CategoryService } from '../category.service';
import { gameArtworkUrl, isSampleCover, isUploadedGameMedia } from '../../store/store-presentation';

const MAX_UPLOAD_BYTES = 5 * 1024 * 1024;
const MAX_PACKAGE_BYTES = 50 * 1024 * 1024;
const ALLOWED_IMAGE_EXTENSIONS = /\.(?:jpe?g|png|webp)$/i;

const guidPattern = /^[a-f0-9]{8}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{4}-[a-f0-9]{12}$/i;
const emptyGuid = '00000000-0000-0000-0000-000000000000';

const requiredText: ValidatorFn = control => control.value.trim() ? null : { required: true };

function normalizedWebUrl(value: string): string | null {
  if (!/^https?:\/\//i.test(value)) return null;
  try {
    const url = new URL(value);
    return url.hostname && !url.username && !url.password ? url.href : null;
  } catch {
    return null;
  }
}

const webUrl: ValidatorFn = control => {
  const value: string = control.value.trim();
  return !value || normalizedWebUrl(value) ? null : { webUrl: true };
};

const imageUrl: ValidatorFn = control => {
  const value: string = control.value.trim();
  return !value || isUploadedGameMedia(value) || normalizedWebUrl(value) ? null : { webUrl: true };
};

const coverUrl: ValidatorFn = control => isSampleCover(control.value.trim()) ? null : imageUrl(control);

const cents: ValidatorFn = control => {
  const value: number | null = control.value;
  if (value === null) return null;
  // At 2^46, adjacent JavaScript numbers are more than one cent apart.
  if (value >= 2 ** 46) return { pricePrecision: true };
  return /^\d+(?:\.\d{1,2})?$/.test(String(value)) ? null : { cents: true };
};

const validReleaseDate: ValidatorFn = control => {
  const value: string = control.value;
  if (!value) return null;
  if (!/^\d{4}-\d{2}-\d{2}$/.test(value) || value.startsWith('0000')) return { date: true };
  const date = new Date(`${value}T00:00:00Z`);
  return Number.isFinite(date.getTime()) && date.toISOString().startsWith(value)
    ? null : { date: true };
};

const validCategories: ValidatorFn = control => {
  const ids: string[] = control.value.map((id: string) => id.toLowerCase());
  return new Set(ids).size === ids.length && ids.every(id => guidPattern.test(id) && id !== emptyGuid)
    ? null : { categoryIds: true };
};

const uniqueMedia: ValidatorFn = control => {
  const items: GameMediaInput[] = control.value;
  const seen = new Set<string>();
  const duplicates = new Set<number>();
  items.forEach((item, index) => {
    const trimmed = item.mediaUrl.trim();
    const url = item.type === MediaType.Image && isUploadedGameMedia(trimmed)
      ? trimmed.toLowerCase()
      : normalizedWebUrl(trimmed);
    if (!url) return;
    const key = `${item.type}:${url}`;
    if (seen.has(key)) duplicates.add(index);
    seen.add(key);
  });
  return duplicates.size ? { duplicateMedia: duplicates } : null;
};

function mediaForm(fb: FormBuilder, item?: GameMediaInput) {
  const group = fb.group({
    mediaUrl: fb.nonNullable.control(item?.mediaUrl ?? '', [requiredText, Validators.maxLength(500)]),
    type: fb.nonNullable.control(item?.type ?? MediaType.Image,
      control => control.value === MediaType.Image || control.value === MediaType.Video ? null : { mediaType: true }),
    displayOrder: fb.control(item?.displayOrder ?? 0,
      [Validators.required, Validators.min(0), Validators.max(2_147_483_647), Validators.pattern(/^\d+$/)]),
  });
  group.controls.mediaUrl.addValidators(control =>
    group.controls.type.value === MediaType.Image ? imageUrl(control) : webUrl(control));
  group.controls.mediaUrl.updateValueAndValidity({ emitEvent: false });
  return group;
}

@Component({
  imports: [DatePipe, ReactiveFormsModule, RouterLink],
  templateUrl: './game-form.html',
  styleUrl: './game-form.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class GameForm {
  private readonly api = inject(AdminGameService);
  private readonly categoryApi = inject(CategoryService);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder);
  private readonly destroy = inject(DestroyRef);
  private readonly reload = new Subject<void>();

  protected readonly gameId = signal<string | null>(null);
  protected readonly game = signal<GameDetails | null>(null);
  protected readonly categories = signal<Category[]>([]);
  protected readonly loading = signal(true);
  protected readonly loadError = signal('');
  protected readonly saving = signal(false);
  protected readonly uploadingSlot = signal<string | null>(null);
  protected readonly uploadError = signal('');
  protected readonly packageInfo = signal<AdminGamePackageInfo | null>(null);
  protected readonly packageBusy = signal(false);
  protected readonly packageError = signal('');
  protected readonly packageNotice = signal('');
  protected readonly error = signal('');
  protected readonly notice = signal('');
  protected readonly nextStatus = this.fb.control<GameStatus | null>(null);
  protected readonly confirmation = signal<GameStatus | null>(null);
  protected readonly status = GameStatus;
  protected readonly mediaType = MediaType;
  protected readonly statusLabels = gameStatusLabels;
  protected readonly previewUrl = gameArtworkUrl;

  protected readonly form = this.fb.nonNullable.group({
    title: ['', [requiredText, Validators.maxLength(200)]],
    slug: ['', [Validators.required, Validators.maxLength(200), Validators.pattern(/^[a-z0-9]+(?:-[a-z0-9]+)*$/)]],
    description: ['', requiredText],
    price: this.fb.control<number | null>(null, [Validators.required, Validators.min(0), cents]),
    currency: ['VND', [Validators.required, Validators.pattern(/^[A-Za-z]{3}$/)]],
    discountPercent: this.fb.control<number | null>(0, [Validators.required, Validators.min(0), Validators.max(100), Validators.pattern(/^\d+$/)]),
    coverImageUrl: ['', [Validators.maxLength(500), coverUrl]],
    bannerImageUrl: ['', [Validators.maxLength(500), imageUrl]],
    trailerUrl: ['', [Validators.maxLength(500), webUrl]],
    publisher: ['', Validators.maxLength(100)],
    developer: ['', Validators.maxLength(100)],
    releaseDate: ['', validReleaseDate],
    minimumRequirements: '',
    recommendedRequirements: '',
    categoryIds: this.fb.nonNullable.control<string[]>([], [Validators.maxLength(100), validCategories]),
    media: this.fb.array<ReturnType<typeof mediaForm>>([], [Validators.maxLength(100), uniqueMedia]),
  });
  protected readonly media = this.form.controls.media;

  constructor() {
    combineLatest([this.route.paramMap, this.reload.pipe(startWith(undefined))]).pipe(
      switchMap(([params]) => {
        const id = params.get('id');
        this.loading.set(true);
        this.loadError.set('');
        this.error.set('');
        this.notice.set('');
        this.packageError.set('');
        this.packageNotice.set('');
        this.packageInfo.set(null);
        this.confirmation.set(null);
        this.gameId.set(id);
        return forkJoin({
          game: id ? this.api.get(id) : of(null),
          categories: this.categoryApi.list(),
          pkg: id ? this.api.getPackage(id).pipe(catchError(() => of(null))) : of(null),
        }).pipe(
          catchError(error => {
            this.loading.set(false);
            this.loadError.set(catalogError(error));
            return of(null);
          }),
        );
      }),
      takeUntilDestroyed(this.destroy),
    ).subscribe(data => {
      if (data) {
        this.categories.set(data.categories);
        this.packageInfo.set(data.pkg);
        this.loadForm(data.game);
        this.loading.set(false);
      }
    });
  }

  protected retry(): void {
    this.reload.next();
  }

  protected get priceError(): string {
    const price = this.form.controls.price;
    if (price.hasError('pricePrecision')) return 'Giá quá lớn để giữ chính xác phần thập phân trên trình duyệt.';
    if (price.hasError('required')) return 'Vui lòng nhập giá bán (nhập 0 cho trò chơi miễn phí).';
    return this.fieldError(price, 'Giá bán', 'Nhập giá không âm với tối đa 2 chữ số thập phân.');
  }

  protected get categoryError(): string {
    return this.fieldError(this.form.controls.categoryIds, 'Thể loại',
      'Chọn các thể loại hợp lệ và không trùng lặp.', 'Chọn tối đa 100 thể loại.');
  }

  protected get mediaError(): string {
    const server = this.media.getError('server');
    if (typeof server === 'string') return server;
    return this.media.hasError('maxlength') ? 'Chỉ thêm tối đa 100 mục media.' : '';
  }

  protected fieldError(control: AbstractControl, label: string, invalid = '', tooLong = ''): string {
    const errors = control.errors;
    if (!errors) return '';
    if (typeof errors['server'] === 'string') return errors['server'];
    if (errors['required']) return `${label} là bắt buộc.`;
    if (errors['maxlength']) return tooLong || `${label} tối đa ${errors['maxlength'].requiredLength} ký tự.`;
    if (errors['webUrl']) return 'Nhập đường dẫn HTTP hoặc HTTPS đầy đủ và không chứa thông tin đăng nhập.';
    return invalid;
  }

  protected mediaUrlError(item: ReturnType<typeof mediaForm>, index: number): string {
    const errors: Set<number> | null = this.media.getError('duplicateMedia');
    return this.fieldError(item.controls.mediaUrl, 'Đường dẫn media') ||
      (errors?.has(index) ? 'Đường dẫn này đã tồn tại cho cùng loại media.' : '');
  }

  protected toggleCategory(id: string, checked: boolean): void {
    const control = this.form.controls.categoryIds;
    if (control.value.includes(id) === checked) return;
    control.setValue(checked ? [...control.value, id] : control.value.filter(item => item !== id));
    control.markAsDirty();
  }

  protected addMedia(): void {
    if (this.media.length >= 100) return;
    this.media.push(mediaForm(this.fb));
    this.media.markAsDirty();
  }

  protected removeMedia(index: number): void {
    this.media.removeAt(index);
    this.media.markAsDirty();
  }

  protected onMediaTypeChange(index: number): void {
    this.media.at(index)?.controls.mediaUrl.updateValueAndValidity();
    this.media.updateValueAndValidity();
  }

  protected uploadImage(event: Event, slot: 'cover' | 'banner' | number): void {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!file || this.uploadingSlot() !== null) return;

    this.uploadError.set('');
    if (!ALLOWED_IMAGE_EXTENSIONS.test(file.name)) {
      this.uploadError.set('Chỉ hỗ trợ tệp ảnh JPG, PNG hoặc WebP.');
      return;
    }
    if (file.size > MAX_UPLOAD_BYTES) {
      this.uploadError.set('Dung lượng hình ảnh không được vượt quá 5 MB.');
      return;
    }

    const slotKey = typeof slot === 'number' ? `media-${slot}` : slot;
    this.uploadingSlot.set(slotKey);
    this.api.uploadMedia(file).pipe(
      takeUntilDestroyed(this.destroy),
      finalize(() => this.uploadingSlot.set(null)),
    ).subscribe({
      next: ({ url }) => {
        if (slot === 'cover') {
          this.form.controls.coverImageUrl.setValue(url);
          this.form.controls.coverImageUrl.markAsDirty();
        } else if (slot === 'banner') {
          this.form.controls.bannerImageUrl.setValue(url);
          this.form.controls.bannerImageUrl.markAsDirty();
        } else {
          const item = this.media.at(slot);
          if (item) {
            item.controls.type.setValue(MediaType.Image);
            item.controls.mediaUrl.setValue(url);
            item.controls.mediaUrl.markAsDirty();
            this.media.markAsDirty();
          }
        }
      },
      error: error => this.uploadError.set(catalogError(error)),
    });
  }

  protected formatBytes(bytes: number | null | undefined): string {
    if (bytes === null || bytes === undefined || bytes <= 0) return '';
    if (bytes < 1024) return `${bytes} B`;
    if (bytes < 1024 * 1024) return `${(bytes / 1024).toFixed(1).replace('.', ',')} KB`;
    return `${(bytes / (1024 * 1024)).toFixed(1).replace('.', ',')} MB`;
  }

  protected uploadGamePackage(event: Event): void {
    const id = this.gameId();
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0];
    input.value = '';
    if (!id || !file || this.packageBusy()) return;

    this.packageError.set('');
    this.packageNotice.set('');
    if (!/\.zip$/i.test(file.name)) {
      this.packageError.set('Chỉ hỗ trợ tệp cài đặt định dạng .zip.');
      return;
    }
    if (file.size > MAX_PACKAGE_BYTES) {
      this.packageError.set('Dung lượng tệp cài đặt không được vượt quá 50 MB.');
      return;
    }

    this.packageBusy.set(true);
    this.api.uploadPackage(id, file).pipe(
      takeUntilDestroyed(this.destroy),
      finalize(() => this.packageBusy.set(false)),
    ).subscribe({
      next: info => {
        if (this.gameId() !== id) return;
        this.packageInfo.set(info);
        this.packageNotice.set('Đã tải lên tệp cài đặt trò chơi (.zip) thành công.');
      },
      error: error => {
        if (this.gameId() === id) this.packageError.set(catalogError(error));
      },
    });
  }

  protected deleteGamePackage(): void {
    const id = this.gameId();
    if (!id || this.packageBusy()) return;

    this.packageError.set('');
    this.packageNotice.set('');
    this.packageBusy.set(true);
    this.api.deletePackage(id).pipe(
      takeUntilDestroyed(this.destroy),
      finalize(() => this.packageBusy.set(false)),
    ).subscribe({
      next: info => {
        if (this.gameId() !== id) return;
        this.packageInfo.set(info);
        this.packageNotice.set('Đã xóa tệp tùy chỉnh. Trò chơi đã chuyển về gói tải xuống mặc định của GameVault.');
      },
      error: error => {
        if (this.gameId() === id) this.packageError.set(catalogError(error));
      },
    });
  }

  protected save(): void {
    if (this.form.invalid || this.saving() || this.confirmation() !== null) return;
    this.error.set('');
    this.notice.set('');
    const value = this.form.getRawValue();
    const media = value.media.map(item => ({
      ...item, mediaUrl: item.mediaUrl.trim(), displayOrder: item.displayOrder!,
    }));

    const date = this.game()?.releaseDate;
    const input: GameInput = {
      ...value, price: value.price!, discountPercent: value.discountPercent!, media,
      title: value.title.trim(), description: value.description.trim(), currency: value.currency.toUpperCase(),
      coverImageUrl: value.coverImageUrl.trim() || null, bannerImageUrl: value.bannerImageUrl.trim() || null,
      trailerUrl: value.trailerUrl.trim() || null, publisher: value.publisher.trim() || null,
      developer: value.developer.trim() || null, minimumRequirements: value.minimumRequirements.trim() || null,
      recommendedRequirements: value.recommendedRequirements.trim() || null,
      releaseDate: value.releaseDate
        ? date?.slice(0, 10) === value.releaseDate ? date : `${value.releaseDate}T00:00:00`
        : null,
    };

    this.saving.set(true);
    const id = this.gameId();
    const request = id ? this.api.update(id, input) : this.api.create(input);
    request.pipe(takeUntilDestroyed(this.destroy), finalize(() => this.saving.set(false))).subscribe({
      next: game => {
        if (this.gameId() !== id) return;
        if (id) {
          this.loadForm(game);
          this.notice.set('Đã cập nhật trò chơi thành công.');
        } else {
          void this.router.navigate(['/admin/games', game.id, 'edit'], { replaceUrl: true });
        }
      },
      error: error => {
        if (this.gameId() === id) this.showSaveError(error);
      },
    });
  }

  private showSaveError(error: unknown): void {
    if (error instanceof HttpErrorResponse && (error.status === 400 || error.status === 409)) {
      const body = error.error as { errors?: Record<string, unknown>; detail?: unknown } | null;
      const unmapped: string[] = [];
      let mapped = false;
      for (const [key, messages] of Object.entries(body?.errors ?? {})) {
        if (!Array.isArray(messages)) continue;
        const detail = messages.filter(message => typeof message === 'string').join(' ');
        if (!detail) continue;
        const path = key.replace(/^(?:\$\.|request\.)/i, '').replace(/\[(\d+)\]/g, '.$1')
          .split('.').map(part => part.charAt(0).toLowerCase() + part.slice(1));
        const control = path[0] === 'categoryIds' ? this.form.controls.categoryIds : this.form.get(path);
        if (control && control !== this.form) {
          control.setErrors({ ...control.errors, server: detail });
          mapped = true;
        } else {
          unmapped.push(detail);
        }
      }

      if (error.status === 409 && body?.detail === 'This game slug is already in use.') {
        this.form.controls.slug.setErrors({ server: 'Đường dẫn (slug) này đã được sử dụng.' });
        mapped = true;
      }
      if (error.status === 400 && body?.detail === 'One or more selected categories do not exist.') {
        this.form.controls.categoryIds.setErrors({ server: 'Một hoặc nhiều thể loại đã chọn không tồn tại.' });
        mapped = true;
      }
      if (mapped) {
        this.error.set(unmapped.join(' ') || 'Vui lòng kiểm tra các trường được đánh dấu và thử lại.');
        return;
      }
    }
    if (error instanceof HttpErrorResponse && error.status >= 500) {
      this.error.set('Máy chủ không thể lưu trò chơi lúc này. Vui lòng thử lại.');
      return;
    }
    this.error.set(catalogError(error));
  }

  protected requestStatusChange(): void {
    const next = this.nextStatus.value;
    if (!this.form.dirty && next !== null && next !== this.game()?.status) this.confirmation.set(next);
  }

  protected applyStatus(): void {
    const game = this.game();
    const next = this.confirmation();
    if (!game || next === null || this.saving() || this.form.dirty) return;
    this.confirmation.set(null);
    this.saving.set(true);
    this.error.set('');
    this.notice.set('');
    this.api.updateStatus(game.id, next).pipe(
      takeUntilDestroyed(this.destroy), finalize(() => this.saving.set(false)),
    ).subscribe({
      next: updated => {
        if (this.gameId() !== updated.id) return;
        this.game.set(updated);
        this.nextStatus.setValue(updated.status);
        this.notice.set(`Đã cập nhật trạng thái thành ${this.statusLabels[updated.status]}.`);
      },
      error: error => {
        if (this.gameId() === game.id) this.error.set(catalogError(error));
      },
    });
  }

  private loadForm(game: GameDetails | null): void {
    this.game.set(game);
    this.nextStatus.setValue(game?.status ?? null);
    this.media.clear();
    for (const item of game?.media ?? []) this.media.push(mediaForm(this.fb, item));
    this.form.reset({
      title: game?.title ?? '', slug: game?.slug ?? '', description: game?.description ?? '',
      price: game?.price ?? null, currency: game?.currency ?? 'VND', discountPercent: game?.discountPercent ?? 0,
      coverImageUrl: game?.coverImageUrl ?? '', bannerImageUrl: game?.bannerImageUrl ?? '', trailerUrl: game?.trailerUrl ?? '',
      publisher: game?.publisher ?? '', developer: game?.developer ?? '', releaseDate: game?.releaseDate?.slice(0, 10) ?? '',
      minimumRequirements: game?.minimumRequirements ?? '', recommendedRequirements: game?.recommendedRequirements ?? '',
      categoryIds: game?.categories.map(category => category.id) ?? [],
      media: game?.media ?? [],
    });
  }
}
