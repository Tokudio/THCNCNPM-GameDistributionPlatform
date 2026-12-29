import {
  afterNextRender, ChangeDetectionStrategy, Component, computed, ElementRef, inject, Injector, input, signal, viewChild,
} from '@angular/core';
import { RouterLink } from '@angular/router';
import { Order, OrderStatus, PaymentStatus } from '../../../core/models/order.models';
import { WalletStatus } from '../../../core/models/wallet.models';
import { WalletCheckoutStore } from '../../../core/services/wallet-checkout-store';
import { WalletStore } from '../../../core/services/wallet-store';
import { minorUnits } from '../../store/store-presentation';
import { money, walletStatus } from '../../wallet/wallet-presentation';

const decimal = /^\d+(?:\.\d{1,2})?$/;

@Component({
  selector: 'app-wallet-payment',
  imports: [RouterLink],
  templateUrl: './wallet-payment.html',
  styleUrl: './wallet-payment.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class WalletPayment {
  readonly order = input.required<Order>();
  protected readonly checkout = inject(WalletCheckoutStore);
  protected readonly wallet = inject(WalletStore).summary();
  private readonly injector = inject(Injector);
  private readonly heading = viewChild<ElementRef<HTMLElement>>('confirmHeading');
  private readonly trigger = viewChild<ElementRef<HTMLButtonElement>>('confirmTrigger');
  private readonly confirming = signal<string | null>(null);
  protected readonly active = computed(() => {
    const state = this.checkout.state();
    return state?.orderId === this.order().id ? state : null;
  });
  protected readonly confirmation = computed(() => this.confirming() === this.order().id && this.canPay());
  protected readonly money = money;
  protected readonly label = walletStatus;
  protected readonly reason = computed(() => {
    const order = this.order();
    const value = this.wallet.state().value;
    if (!value) return null;
    if (order.status !== OrderStatus.Pending || order.paymentStatus === PaymentStatus.Succeeded || order.items.length !== 1 ||
        !decimal.test(order.totalAmount) || minorUnits(order.totalAmount) <= 0n) return 'Đơn hàng không đủ điều kiện thanh toán bằng ví.';
    if (order.currency !== 'VND' || value.currency !== 'VND') return 'Ví chỉ hỗ trợ thanh toán đơn hàng bằng VND.';
    if (!value.exists) return 'Bạn chưa có ví. Hãy gửi yêu cầu nạp tiền để bắt đầu.';
    if (value.status === WalletStatus.Frozen) return 'Ví đang bị khóa.';
    if (value.status !== WalletStatus.Active || !decimal.test(value.balance)) return 'Chưa xác minh được số dư khả dụng.';
    return minorUnits(value.balance) < minorUnits(order.totalAmount) ? 'Số dư ví không đủ.' : null;
  });
  protected readonly canPay = computed(() => !!this.wallet.state().value && !this.reason() &&
    !this.checkout.busy() && !this.checkout.blocksPayment(this.order().id));

  protected confirm(): void {
    if (!this.canPay()) return;
    this.confirming.set(this.order().id);
    afterNextRender(() => this.heading()?.nativeElement.focus(), { injector: this.injector });
  }

  protected cancel(): void {
    this.confirming.set(null);
    afterNextRender(() => this.trigger()?.nativeElement.focus(), { injector: this.injector });
  }

  protected pay(): void {
    if (!this.confirmation()) return;
    this.confirming.set(null);
    this.checkout.pay(this.order());
  }
}
