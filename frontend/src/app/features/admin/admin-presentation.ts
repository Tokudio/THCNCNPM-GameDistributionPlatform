import { OrderStatus, PaymentMethod, PaymentStatus } from '../../core/models/order.models';

export const orderStatusLabel = (status: OrderStatus): string => ({
  [OrderStatus.Pending]: 'Chờ thanh toán',
  [OrderStatus.Paid]: 'Đã thanh toán',
  [OrderStatus.Cancelled]: 'Đã hủy',
  [OrderStatus.Refunded]: 'Đã hoàn tiền',
})[status] ?? 'Chưa xác định';

export const paymentStatusLabel = (status: PaymentStatus | null): string => status === null ? 'Chưa có giao dịch' : ({
  [PaymentStatus.Pending]: 'Đang chờ', [PaymentStatus.Succeeded]: 'Thành công', [PaymentStatus.Failed]: 'Thất bại',
})[status] ?? 'Chưa xác định';

export const orderStatusTone = (status: OrderStatus): string => status === OrderStatus.Paid ? 'positive' :
  status === OrderStatus.Cancelled ? 'negative' : 'pending';

export const paymentStatusTone = (status: PaymentStatus | null): string => status === PaymentStatus.Succeeded ? 'positive' :
  status === PaymentStatus.Failed ? 'negative' : status === PaymentStatus.Pending ? 'pending' : '';

export const paymentMethodLabel = (method: number): string => ({
  [PaymentMethod.Mock]: 'Thanh toán mô phỏng',
  [PaymentMethod.VnPay]: 'VnPay',
  [PaymentMethod.Wallet]: 'Ví (mô phỏng)',
})[method as PaymentMethod] ?? 'Chưa xác định';

export const accountStatusLabel = (active: boolean): string => active ? 'Đang hoạt động' : 'Tạm khóa';

export const accountInitial = (name: string, email: string | null): string =>
  (name.trim() || email || '?').charAt(0).toUpperCase();
