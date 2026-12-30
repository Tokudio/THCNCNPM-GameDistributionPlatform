import { InjectionToken } from '@angular/core';
import { WalletStatus, WalletTopup, WalletTopupChannel, WalletTopupStatus, WalletTransactionType } from '../../core/models/wallet.models';
import { formatMoney } from '../store/store-presentation';

export const WALLET_VNPAY_REDIRECT = new InjectionToken<(url: string) => void>('WALLET_VNPAY_REDIRECT', {
  providedIn: 'root',
  factory: () => (url: string) => window.location.assign(url),
});

export const topupFilters = [
  { value: '', label: 'Tất cả trạng thái' },
  { value: '0', label: 'Chờ duyệt' },
  { value: '1', label: 'Đã duyệt' },
  { value: '2', label: 'Đã từ chối' },
] as const;

export function topupFilter(value: string): WalletTopupStatus | null {
  switch (value) {
    case '0': return WalletTopupStatus.Pending;
    case '1': return WalletTopupStatus.Approved;
    case '2': return WalletTopupStatus.Rejected;
    default: return null;
  }
}

export const topupStatus = (status: WalletTopupStatus) =>
  topupFilters.find(option => option.value === String(status))?.label ?? 'Chưa xác định';

export function topupChannelLabel(channel?: WalletTopupChannel): string {
  return channel === 'Vnpay' ? 'VNPay' : 'Thủ công';
}

export function topupStatusFor(request: Pick<WalletTopup, 'status' | 'channel'>): string {
  if (request.channel === 'Vnpay') {
    switch (request.status) {
      case WalletTopupStatus.Pending: return 'Chờ thanh toán';
      case WalletTopupStatus.Approved: return 'Thành công';
      case WalletTopupStatus.Rejected: return 'Thất bại';
      default: return 'Chưa xác định';
    }
  }
  return topupStatus(request.status);
}

export const statusTone = (status: WalletTopupStatus): string =>
  status === WalletTopupStatus.Approved ? 'positive' : status === WalletTopupStatus.Rejected ? 'negative' : 'pending';
export const walletStatus = (status: WalletStatus | null): string =>
  status === WalletStatus.Frozen ? 'Đang bị khóa' : status === WalletStatus.Active ? 'Đang hoạt động' : 'Chưa mở ví';
export function transactionLabel(type: WalletTransactionType): string {
  switch (type) {
    case WalletTransactionType.TopupCredit: return 'Nạp tiền (Thủ công)';
    case WalletTransactionType.VnPayCredit: return 'Nạp tiền qua VNPay';
    case WalletTransactionType.PurchaseDebit: return 'Thanh toán';
    case WalletTransactionType.RefundCredit: return 'Hoàn tiền trò chơi';
    default: return 'Giao dịch';
  }
}
export const money = (value: string, currency = 'VND'): string =>
  /^\d+(?:\.\d{1,2})?$/.test(value) ? formatMoney(value, currency) : '—';

const vietnamTime = new Intl.DateTimeFormat('vi-VN', {
  timeZone: 'Asia/Ho_Chi_Minh', dateStyle: 'medium', timeStyle: 'short',
});
export function walletTime(value: string): string {
  const date = new Date(value);
  return Number.isNaN(date.getTime()) ? '—' : vietnamTime.format(date);
}

export function amountError(amount: string): string | null {
  if (!amount) return 'Hãy nhập số tiền muốn nạp.';
  if (/^\d{17,}$/.test(amount)) return 'Số tiền tối đa 16 chữ số.';
  if (!/^\d{1,16}$/.test(amount) || !/[1-9]/.test(amount)) {
    return 'Hãy nhập số nguyên dương, chỉ gồm chữ số từ 0 đến 9.';
  }
  return null;
}
