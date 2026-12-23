import { afterNextRender, ChangeDetectionStrategy, Component, computed, ElementRef, inject, Injector, signal, viewChild } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule } from '@angular/forms';
import { toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { distinctUntilChanged, map } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { WalletTopupStatus } from '../../../core/models/wallet.models';
import { WalletStore } from '../../../core/services/wallet-store';
import { WalletFeedback } from '../wallet-feedback/wallet-feedback';
import { money, statusTone, topupStatus, walletTime } from '../wallet-presentation';

type Decision = 'approve' | 'reject';

@Component({
  imports: [ReactiveFormsModule, RouterLink, WalletFeedback],
  templateUrl: './topup-detail.html',
  styleUrl: './topup-detail.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class TopupDetail {
  private readonly route = inject(ActivatedRoute);
  private readonly auth = inject(AuthService);
  private readonly injector = inject(Injector);
  private readonly confirmHeading = viewChild<ElementRef<HTMLElement>>('confirmHeading');
  private readonly reviewTrigger = viewChild<ElementRef<HTMLButtonElement>>('reviewTrigger');
  protected readonly wallet = inject(WalletStore);
  protected readonly admin = this.route.snapshot.data['reviewWallet'] === true;
  protected readonly destination = this.admin ? '/admin/wallet/topups' : '/wallet';
  private readonly id = toSignal(this.route.paramMap.pipe(
    map(params => params.get('id')), distinctUntilChanged(),
  ), { initialValue: this.route.snapshot.paramMap.get('id') });
  protected readonly detail = this.admin ? this.wallet.adminTopup(this.id) : this.wallet.topup(this.id);
  protected readonly adminData = computed(() => {
    const value = this.detail.state().value;
    return value && 'topup' in value ? value : null;
  });
  protected readonly topup = computed(() => {
    const value = this.detail.state().value;
    return value && 'topup' in value ? value.topup : value;
  });
  protected readonly self = computed(() => {
    const data = this.adminData();
    if (!data) return false;
    if (typeof data.canReview === 'boolean') return !data.canReview;
    if (data.allowSelfReview === true) return false;
    const user = this.auth.currentUser();
    return !!user && data.userId.toLowerCase() === user.id.toLowerCase();
  });
  protected readonly pending = WalletTopupStatus.Pending;
  private readonly choice = signal<{ id: string; session: symbol; decision: Decision } | null>(null);
  protected readonly decision = computed(() => {
    const selected = this.choice();
    const topup = this.topup();
    return selected && selected.session === this.auth.verifiedSessionScope() &&
      topup?.id === selected.id && topup.status === this.pending ? selected.decision : null;
  });
  protected readonly reason = new FormControl('', { nonNullable: true });
  protected readonly form = new FormGroup({ reason: this.reason });
  private readonly reasonValue = toSignal(this.reason.valueChanges, { initialValue: '' });
  protected readonly reasonError = computed(() => this.validateReason(this.reasonValue()));
  protected readonly attempted = signal(false);
  protected readonly money = money;
  protected readonly date = walletTime;
  protected readonly label = topupStatus;
  protected readonly tone = statusTone;

  protected open(decision: Decision): void {
    const topup = this.topup();
    const session = this.auth.verifiedSessionScope();
    if (!topup || !session || topup.status !== this.pending || this.self() || this.wallet.locked()) return;
    this.reason.reset();
    this.attempted.set(false);
    this.choice.set({ id: topup.id, session, decision });
    afterNextRender(() => this.confirmHeading()?.nativeElement.focus(), { injector: this.injector });
  }

  protected cancel(): void {
    this.choice.set(null);
    afterNextRender(() => this.reviewTrigger()?.nativeElement.focus(), { injector: this.injector });
  }

  protected submit(): void {
    const topup = this.topup();
    const decision = this.decision();
    this.attempted.set(true);
    if (!topup || !decision || this.self() || this.wallet.locked()) return;
    if (decision === 'reject' && this.validateReason(this.reason.value)) return;
    this.wallet.review(topup.id, decision === 'approve'
      ? { decision, rejectionReason: null }
      : { decision, rejectionReason: this.reason.value.trim() });
    this.choice.set(null);
  }

  private validateReason(value: string): string | null {
    if (!value.trim()) return 'Hãy nhập lý do từ chối.';
    if (value.trim().length > 500) return 'Lý do tối đa 500 ký tự.';
    if (/[\p{Cc}]/u.test(value)) return 'Lý do không chứa ký tự điều khiển hoặc xuống dòng.';
    return null;
  }
}
