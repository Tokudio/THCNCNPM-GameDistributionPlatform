import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed, toObservable, toSignal } from '@angular/core/rxjs-interop';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { filter, finalize, map, takeUntil } from 'rxjs';
import { AuthService } from '../../../core/auth/auth.service';
import { MockPaymentOutcome, OrderStatus, PaymentMethod } from '../../../core/models/order.models';
import { OrderService } from '../../../core/services/order.service';
import { WalletCheckoutStore } from '../../../core/services/wallet-checkout-store';
import { GameArtwork } from '../../store/components/game-artwork/game-artwork';
import { formatMoney, minorUnits } from '../../store/store-presentation';
import { checkoutError, loadCheckoutOrder } from '../checkout-state';
import { WalletPayment } from '../wallet-payment/wallet-payment';

@Component({
  imports: [RouterLink, GameArtwork, WalletPayment],
  templateUrl: './order-checkout.html',
  styleUrl: './order-checkout.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class OrderCheckout {
  private readonly orders = inject(OrderService);
  private readonly router = inject(Router);
  private readonly destroyRef = inject(DestroyRef);
  private readonly auth = inject(AuthService);
  private readonly sessionChanges = toObservable(this.auth.verifiedSessionScope);
  protected readonly walletPayment = inject(WalletCheckoutStore);
  private readonly selection = signal<{ id: string; scope: symbol } | null>(null);
  protected readonly confirm = toSignal(inject(ActivatedRoute).data.pipe(map(data => data['confirm'] === true)),
    { initialValue: false });
  protected readonly checkout = loadCheckoutOrder();
  protected readonly status = OrderStatus;
  protected readonly outcome = MockPaymentOutcome;
  protected readonly method = PaymentMethod;
  protected readonly money = formatMoney;
  protected readonly minorUnits = minorUnits;
  protected readonly processing = signal(false);
  protected readonly failure = signal<{ id: string; message: string; needsStatusCheck: boolean } | null>(null);

  protected useWallet(id: string): boolean {
    const choice = this.selection();
    return this.walletPayment.blocksPayment(id) || (choice?.id === id && choice.scope === this.auth.verifiedSessionScope());
  }

  protected selectWallet(id: string): void {
    const scope = this.auth.verifiedSessionScope();
    if (scope && !this.processing() && !this.statusCheckRequired(id)) this.selection.set({ id, scope });
  }

  protected selectMock(id: string): void {
    if (!this.walletPayment.blocksPayment(id)) this.selection.set(null);
  }

  protected statusCheckRequired(id: string): boolean {
    const failure = this.failure();
    return failure?.id === id && failure.needsStatusCheck;
  }

  protected pay(id: string, outcome: MockPaymentOutcome): void {
    const state = this.checkout.state();
    const session = this.auth.verifiedSessionScope();
    if (!session || !this.confirm() || this.processing() || this.statusCheckRequired(id) || this.useWallet(id) ||
        state.kind !== 'ready' || state.order.id !== id ||
        state.order.status !== OrderStatus.Pending || !state.order.mockPaymentAvailable) return;

    this.processing.set(true);
    this.failure.set(null);
    const origin = this.router.url;
    this.orders.confirm(id, outcome).pipe(
      takeUntil(this.sessionChanges.pipe(filter(scope => scope !== session))),
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.processing.set(false)),
    ).subscribe({
      next: () => {
        if (this.auth.verifiedSessionScope() === session && this.router.url === origin) {
          void this.router.navigate(['/checkout', id, 'result']);
        }
      },
      error: (error: unknown) => {
        if (this.auth.verifiedSessionScope() === session) this.failure.set({
          id,
          message: checkoutError(error).message,
          needsStatusCheck: error instanceof HttpErrorResponse && (error.status < 400 || error.status >= 500),
        });
      },
    });
  }
}
