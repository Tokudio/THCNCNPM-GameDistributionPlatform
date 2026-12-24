import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, effect, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { AbstractControl, FormBuilder, ReactiveFormsModule, ValidationErrors, ValidatorFn, Validators } from '@angular/forms';
import { Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { fieldError, identityPassword, identityPasswordHint, nonBlank } from '../auth/auth-form';

const displayNameLength: ValidatorFn = (control: AbstractControl): ValidationErrors | null => {
  const trimmed = String(control.value ?? '').trim();
  if (!trimmed) return { required: true };
  if (trimmed.length < 2) return { minlength: true };
  if (trimmed.length > 50) return { maxlength: true };
  return null;
};

const matchingNewPasswords: ValidatorFn = (control: AbstractControl): ValidationErrors | null =>
  control.get('newPassword')?.value === control.get('confirmNewPassword')?.value
    ? null
    : { passwordMismatch: true };

@Component({
  imports: [ReactiveFormsModule, RouterLink],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './profile-page.html',
  styleUrl: './profile-page.scss',
})
export class ProfilePage {
  protected readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly fb = inject(FormBuilder);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly passwordHint = identityPasswordHint;

  protected readonly profileForm = this.fb.nonNullable.group({
    displayName: ['', [nonBlank, displayNameLength]],
  });

  protected readonly passwordForm = this.fb.nonNullable.group({
    currentPassword: ['', [Validators.required]],
    newPassword: ['', [Validators.required, identityPassword]],
    confirmNewPassword: ['', [Validators.required]],
  }, { validators: matchingNewPasswords });

  protected readonly savingProfile = signal(false);
  protected readonly profileNotice = signal<{ kind: 'success' | 'error'; text: string } | null>(null);

  protected readonly savingPassword = signal(false);
  protected readonly passwordNotice = signal<{ kind: 'success' | 'error'; text: string } | null>(null);

  protected readonly showCurrent = signal(false);
  protected readonly showNew = signal(false);
  protected readonly showConfirm = signal(false);

  constructor() {
    effect(() => {
      const user = this.auth.currentUser();
      if (user && !this.profileForm.dirty) {
        this.profileForm.patchValue({ displayName: user.displayName }, { emitEvent: false });
      }
    });
  }

  protected get displayNameError(): string | null {
    return fieldError(this.profileForm.controls.displayName, {
      required: 'Vui lòng nhập tên hiển thị.',
      minlength: 'Tên hiển thị phải có ít nhất 2 ký tự.',
      maxlength: 'Tên hiển thị tối đa 50 ký tự.',
    });
  }

  protected get currentPasswordError(): string | null {
    return fieldError(this.passwordForm.controls.currentPassword, {
      required: 'Vui lòng nhập mật khẩu hiện tại.',
    });
  }

  protected get newPasswordError(): string | null {
    return fieldError(this.passwordForm.controls.newPassword, {
      required: 'Vui lòng nhập mật khẩu mới.',
      identityPassword: identityPasswordHint,
    });
  }

  protected get confirmPasswordError(): string | null {
    const control = this.passwordForm.controls.confirmNewPassword;
    return fieldError(control, { required: 'Vui lòng xác nhận mật khẩu mới.' }) ??
      (control.touched && this.passwordForm.hasError('passwordMismatch')
        ? 'Mật khẩu xác nhận không khớp.'
        : null);
  }

  protected saveProfile(): void {
    this.profileForm.markAllAsTouched();
    if (this.profileForm.invalid || this.savingProfile()) return;

    const nextName = this.profileForm.controls.displayName.value.trim();
    this.profileNotice.set(null);
    this.savingProfile.set(true);

    this.auth.updateProfile(nextName).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.savingProfile.set(false)),
    ).subscribe({
      next: res => {
        this.profileForm.reset({ displayName: res.user.displayName });
        this.profileNotice.set({ kind: 'success', text: res.message || 'Cập nhật tên hiển thị thành công.' });
      },
      error: (err: unknown) => {
        this.profileNotice.set({ kind: 'error', text: this.extractError(err, 'Không thể cập nhật tên hiển thị lúc này.') });
      },
    });
  }

  protected savePassword(): void {
    this.passwordForm.markAllAsTouched();
    if (this.passwordForm.invalid || this.savingPassword()) return;

    const { currentPassword, newPassword } = this.passwordForm.getRawValue();
    this.passwordNotice.set(null);
    this.savingPassword.set(true);

    this.auth.changePassword(currentPassword, newPassword).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.savingPassword.set(false)),
    ).subscribe({
      next: res => {
        this.passwordForm.reset({ currentPassword: '', newPassword: '', confirmNewPassword: '' });
        this.showCurrent.set(false);
        this.showNew.set(false);
        this.showConfirm.set(false);
        this.passwordNotice.set({ kind: 'success', text: res.message || 'Đổi mật khẩu thành công.' });
      },
      error: (err: unknown) => {
        this.passwordNotice.set({ kind: 'error', text: this.extractError(err, 'Không thể đổi mật khẩu lúc này.') });
      },
    });
  }

  protected logout(): void {
    this.auth.logout();
    void this.router.navigate(['/login'], { replaceUrl: true });
  }

  private extractError(error: unknown, fallback: string): string {
    if (error instanceof HttpErrorResponse) {
      const body = error.error as { detail?: unknown; errors?: Record<string, unknown> } | null;
      const fields = Object.values(body?.errors ?? {}).flat()
        .filter((msg): msg is string => typeof msg === 'string');
      if (fields.length) return fields[0];
      if (typeof body?.detail === 'string' && body.detail.trim()) return body.detail;
    }
    return fallback;
  }
}
