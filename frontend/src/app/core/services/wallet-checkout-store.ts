import { computed, DestroyRef, effect, inject, Injectable, signal, untracked } from '@angular/core';
import { takeUntilDestroyed, toObservable } from '@angular/core/rxjs-interop';
import { EMPTY, filter, switchMap, takeUntil } from 'rxjs';
import { AuthService } from '../auth/auth.service';
import { Order, OrderStatus, PaymentMethod, PaymentStatus } from '../models/order.models';
import { WalletCheckoutReceipt } from '../models/wallet.models';
import { OrderService } from './order.service';
import { UserLibraryService } from './user-library.service';
import { WalletApiService, walletProblem } from './wallet-api.service';
import { WalletStore } from './wallet-store';

type Phase = 'sending' | 'uncertain' | 'checking' | 'needs-verification' | 'verified' | 'error';
interface CheckoutAction {
  session: symbol;
  key: string;
  orderId: string;
  gameId: string;
  phase: Phase;
  text: string;
  issue?: string | null;
  receipt?: WalletCheckoutReceipt;
}

@Injectable({ providedIn: 'root' })
export class WalletCheckoutStore {
  private readonly auth = inject(AuthService);
  private readonly api = inject(WalletApiService);
  private readonly orders = inject(OrderService);
  private readonly library = inject(UserLibraryService);
  private readonly wallet = inject(WalletStore);
  private readonly destroy = inject(DestroyRef);
  private readonly session = this.auth.verifiedSessionScope;
  private readonly changes = toObservable(this.session);
  private readonly entry = signal<CheckoutAction | null>(null);

  readonly state = computed(() => {
    const entry = this.active();
    if (!entry) return null;
    const { orderId, gameId, phase, text, issue } = entry;
    return { orderId, gameId, phase, text, issue };
  });

  constructor() {
    effect(() => {
      const session = this.session();
      untracked(() => {
        if (this.entry()?.session !== session) this.entry.set(null);
      });
    });
  }

  busy(id?: string): boolean {
    const entry = this.active();
    return !!entry && (!id || entry.orderId === id) &&
      entry.phase !== 'error' && entry.phase !== 'verified';
  }

  blocksPayment(id: string): boolean {
    const action = this.active();
    return this.busy(id) || (action?.orderId === id &&
      (action.phase === 'verified' || action.issue === 'wallet_order_paid' || action.issue === 'wallet_order_cancelled'));
  }

  pay(order: Order): void {
    const session = this.session();
    if (!session || !this.auth.hasVerifiedSession() || this.busy() || this.blocksPayment(order.id) ||
        order.status !== OrderStatus.Pending || order.paymentStatus === PaymentStatus.Succeeded || order.items.length !== 1) return;
    this.send({
      session, key: crypto.randomUUID(), orderId: order.id, gameId: order.items[0].gameId,
      phase: 'sending', text: '',
    }, false);
  }

  retry(id: string): void {
    const original = this.active();
    if (original?.orderId === id && original.phase === 'uncertain' && this.auth.hasVerifiedSession()) {
      this.send(original, true);
    }
  }

  receipt(id: string): void {
    const original = this.active();
    if (original?.orderId !== id || original.phase !== 'uncertain' || !this.auth.hasVerifiedSession()) return;
    const checking: CheckoutAction = { ...original, phase: 'checking', text: 'Đang tra biên nhận…' };
    this.entry.set(checking);
    this.api.checkoutReceipt(original.key).pipe(
      takeUntil(this.changes.pipe(filter(scope => scope !== original.session))),
      takeUntilDestroyed(this.destroy),
    ).subscribe({
      next: receipt => this.acceptReceipt(checking, receipt),
      error: error => {
        if (this.active() === checking) this.entry.set({ ...original, text: walletProblem(error).message });
      },
    });
  }

  check(id: string): void {
    const action = this.active();
    if (action?.orderId !== id || !['uncertain', 'needs-verification'].includes(action.phase) ||
        !this.auth.hasVerifiedSession()) return;
    this.verify(action);
  }

  private active(): CheckoutAction | null {
    const current = this.entry();
    return current?.session === this.session() ? current : null;
  }

  private send(original: CheckoutAction, retry: boolean): void {
    const sending: CheckoutAction = { ...original, phase: 'sending', text: 'Đang gửi yêu cầu thanh toán…', issue: null };
    this.entry.set(sending);
    this.api.payOrder(sending.orderId, sending.key).pipe(
      takeUntil(this.changes.pipe(filter(scope => scope !== sending.session))),
      takeUntilDestroyed(this.destroy),
    ).subscribe({
      next: receipt => this.acceptReceipt(sending, receipt),
      error: error => {
        if (this.active() !== sending) return;
        const problem = walletProblem(error);
        this.entry.set({ ...sending, phase: retry || problem.uncertain ? 'uncertain' : 'error',
          text: problem.message, issue: problem.code });
        if (problem.code === 'insufficient_funds' || problem.code === 'wallet_frozen') this.wallet.refresh();
      },
    });
  }

  private acceptReceipt(action: CheckoutAction, receipt: WalletCheckoutReceipt): void {
    if (this.active() !== action) return;
    // A successful POST always disables further sends for this intent, even if its response is incomplete.
    const receiptMatches = receipt?.orderId === action.orderId && receipt.ownedGameId === action.gameId &&
      receipt.orderStatus === OrderStatus.Paid && receipt.paymentStatus === PaymentStatus.Succeeded;
    this.verify({ ...action, phase: 'needs-verification', receipt: receiptMatches ? receipt : undefined });
  }

  private verify(action: CheckoutAction): void {
    const checking: CheckoutAction = { ...action, phase: 'checking', text: 'Đang kiểm tra đơn hàng và thư viện…' };
    this.entry.set(checking);
    this.orders.get(action.orderId).pipe(
      switchMap(order => {
        if (this.active() !== checking) return EMPTY;
        if (order.id === action.orderId && order.status === OrderStatus.Paid &&
            order.paymentStatus === PaymentStatus.Succeeded && order.paymentMethod === PaymentMethod.Wallet &&
            order.ownershipGranted && order.items.length === 1 && order.items[0].gameId === action.gameId) {
          return this.library.get(action.gameId);
        }
        if (order.id === action.orderId && !action.receipt &&
            (order.status === OrderStatus.Cancelled || (order.status === OrderStatus.Paid &&
              order.paymentMethod != null && order.paymentMethod !== PaymentMethod.Wallet))) {
          this.entry.set({ ...checking, phase: 'error', issue: order.status === OrderStatus.Cancelled
            ? 'wallet_order_cancelled' : 'wallet_order_paid',
          text: order.status === OrderStatus.Cancelled ? 'Đơn hàng đã bị hủy.' :
            'Đơn hàng đã được thanh toán bằng phương thức khác.' });
          return EMPTY;
        }
        this.verificationPending(checking, action);
        return EMPTY;
      }),
      takeUntil(this.changes.pipe(filter(scope => scope !== checking.session))),
      takeUntilDestroyed(this.destroy),
    ).subscribe({
      next: owned => {
        if (this.active() !== checking) return;
        if (owned?.isOwned && owned.gameId === action.gameId) {
          this.entry.set({ ...checking, phase: 'verified', text: 'Thanh toán bằng ví thành công. Trò chơi đã có trong thư viện.' });
          this.wallet.refresh();
        } else this.verificationPending(checking, action);
      },
      error: () => this.verificationPending(checking, action),
    });
  }

  private verificationPending(checking: CheckoutAction, previous: CheckoutAction): void {
    if (this.active() !== checking) return;
    const uncertain = previous.phase === 'uncertain';
    this.entry.set({ ...checking, phase: uncertain ? 'uncertain' : 'needs-verification',
      text: uncertain ? 'Chưa xác nhận kết quả thanh toán. Hãy tra biên nhận hoặc kiểm tra lại trạng thái.'
        : 'Đã nhận phản hồi thanh toán. Chưa xác minh được đơn hàng và quyền sở hữu. Hãy kiểm tra lại.' });
  }
}
