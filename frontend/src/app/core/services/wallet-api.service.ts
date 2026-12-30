import { HttpClient, HttpContext, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { TimeoutError, timeout } from 'rxjs';
import { API_BASE, REQUIRES_AUTH } from '../auth/auth-api';
import {
  AdminWalletTopup, CreateWalletTopup, CreateWalletVnPayTopupResponse, ReviewWalletTopup, WalletOperation,
  WalletPage, WalletQuery, WalletCheckoutReceipt, WalletReceipt, WalletSummary, WalletTopup,
  WalletTransaction, WalletVnPayConfirmResponse,
} from '../models/wallet.models';

const my = API_BASE + '/wallet/my';
const admin = API_BASE + '/admin/wallet';
const requestTimeout = 12_000;

function options(key?: string) {
  return {
    context: new HttpContext().set(REQUIRES_AUTH, true),
    ...(key ? { headers: { 'Idempotency-Key': key } } : {}),
  };
}

function query({ limit, cursor, status }: WalletQuery): HttpParams {
  let params = new HttpParams().set('limit', limit ?? 20);
  if (cursor) params = params.set('cursor', cursor);
  if (status != null) params = params.set('status', status);
  return params;
}

@Injectable({ providedIn: 'root' })
export class WalletApiService {
  private readonly http = inject(HttpClient);

  summary() {
    return this.http.get<WalletSummary>(my, options()).pipe(timeout(requestTimeout));
  }

  transactions(page: WalletQuery = {}) {
    return this.http.get<WalletPage<WalletTransaction>>(my + '/transactions', {
      ...options(), params: query(page),
    }).pipe(timeout(requestTimeout));
  }

  topups(page: WalletQuery = {}) {
    return this.http.get<WalletPage<WalletTopup>>(my + '/topups', {
      ...options(), params: query(page),
    }).pipe(timeout(requestTimeout));
  }

  topup(id: string) {
    return this.http.get<WalletTopup>(my + '/topups/' + encodeURIComponent(id), options()).pipe(timeout(requestTimeout));
  }

  create(body: CreateWalletTopup, key: string) {
    return this.http.post<WalletTopup>(my + '/topups', body, options(key)).pipe(timeout(requestTimeout));
  }

  createDemoTopup(body: CreateWalletTopup, key: string) {
    return this.http.post<WalletReceipt>(my + '/demo-topup', body, options(key)).pipe(timeout(requestTimeout));
  }

  createVnPayTopup(body: CreateWalletTopup) {
    return this.http.post<CreateWalletVnPayTopupResponse>(my + '/topups/vnpay', body, options()).pipe(timeout(requestTimeout));
  }

  confirmVnPayTopupReturn(queryParameters: Record<string, string>) {
    return this.http.post<WalletVnPayConfirmResponse>(
      my + '/topups/vnpay/return', queryParameters, options(),
    ).pipe(timeout(requestTimeout));
  }

  adminTopups(page: WalletQuery = {}) {
    return this.http.get<WalletPage<AdminWalletTopup>>(admin + '/topups', {
      ...options(), params: query(page),
    }).pipe(timeout(requestTimeout));
  }

  adminTopup(id: string) {
    return this.http.get<AdminWalletTopup>(admin + '/topups/' + encodeURIComponent(id), options()).pipe(timeout(requestTimeout));
  }

  review(id: string, body: ReviewWalletTopup, key: string) {
    return this.http.post<WalletReceipt>(
      admin + '/topups/' + encodeURIComponent(id) + '/review', body, options(key),
    ).pipe(timeout(requestTimeout));
  }

  receipt(operation: WalletOperation, key: string) {
    const base = operation === 'create-topup' ? my : admin;
    return this.http.get<WalletReceipt>(base + '/operations/' + operation, options(key)).pipe(timeout(requestTimeout));
  }

  payOrder(id: string, key: string) {
    return this.http.post<WalletCheckoutReceipt>(
      API_BASE + '/orders/' + encodeURIComponent(id) + '/wallet-payment', null, options(key),
    ).pipe(timeout(requestTimeout));
  }

  checkoutReceipt(key: string) {
    return this.http.get<WalletCheckoutReceipt>(my + '/operations/wallet-checkout', options(key)).pipe(timeout(requestTimeout));
  }
}

export interface WalletProblem {
  status: number | null;
  code: string | null;
  message: string;
  uncertain: boolean;
}

const messages = new Map<string, string>([
  ['wallet_unavailable', 'Ví hiện chưa được mở trong môi trường này.'],
  ['wallet_vnpay_unavailable', 'Nạp ví qua VNPay hiện chưa khả dụng trong môi trường này.'],
  ['wallet_demo_unavailable', 'Nạp tiền ảo chỉ khả dụng trong chế độ Wallet Demo trên máy cục bộ.'],
  ['wallet_not_ready', 'Môi trường hiện tại chưa sẵn sàng cho ví. Vui lòng thử lại sau.'],
  ['wallet_frozen', 'Ví đang bị khóa. Bạn vẫn có thể xem số dư và lịch sử.'],
  ['wallet_topup_limits', 'Số tiền nằm ngoài hạn mức nạp áp dụng hiện tại.'],
  ['wallet_daily_credit_limit', 'Yêu cầu này vượt hạn mức nạp trong 24 giờ.'],
  ['wallet_balance_limit', 'Duyệt yêu cầu này sẽ vượt giới hạn số dư ví.'],
  ['wallet_invalid_amount', 'Hãy nhập số tiền nguyên dương bằng VND.'],
  ['wallet_currency_unsupported', 'Ví chỉ hỗ trợ VND.'],
  ['wallet_invalid_review', 'Hãy kiểm tra quyết định và lý do từ chối.'],
  ['wallet_validation_failed', 'Dữ liệu chưa hợp lệ. Vui lòng kiểm tra thông tin đã nhập.'],
  ['wallet_self_review', 'Bạn không thể tự xử lý yêu cầu nạp của mình.'],
  ['wallet_topup_reviewed', 'Yêu cầu đã được xử lý. Thông tin hiện tại đang được tải lại.'],
  ['wallet_operation_conflict', 'Có thao tác đồng thời. Hãy tra kết quả hoặc thử lại cùng yêu cầu.'],
  ['wallet_operation_not_found', 'Chưa tìm thấy biên nhận. Bạn có thể tra lại hoặc gửi lại cùng yêu cầu.'],
  ['wallet_owner_inactive', 'Tài khoản của chủ ví không còn hoạt động.'],
  ['idempotency_key_reused', 'Mã yêu cầu đã được dùng với nội dung khác. Hãy kiểm tra lịch sử.'],
  ['insufficient_funds', 'Số dư ví không đủ.'],
  ['wallet_not_found', 'Bạn chưa có ví để thanh toán.'],
  ['wallet_order_paid', 'Đơn hàng đã được thanh toán. Hãy kiểm tra trạng thái đơn.'],
  ['wallet_order_cancelled', 'Đơn hàng đã bị hủy.'],
  ['wallet_order_ineligible', 'Đơn hàng không đủ điều kiện thanh toán bằng ví.'],
  ['wallet_order_not_found', 'Không tìm thấy đơn hàng của bạn.'],
  ['wallet_game_unavailable', 'Trò chơi hiện không còn khả dụng.'],
  ['game_already_owned', 'Bạn đã sở hữu trò chơi này.'],
  ['operation_outcome_unknown', 'Chưa xác minh được kết quả. Hãy tra biên nhận trước khi gửi yêu cầu mới.'],
]);

export function walletProblem(error: unknown): WalletProblem {
  if (error instanceof TimeoutError) {
    return { status: null, code: 'timeout', message: 'Yêu cầu đã hết thời gian chờ.', uncertain: true };
  }
  const status = error instanceof HttpErrorResponse ? error.status : null;
  const body: unknown = error instanceof HttpErrorResponse ? error.error : null;
  const code = body && typeof body === 'object' && 'code' in body && typeof body.code === 'string' ? body.code : null;
  const message = (code ? messages.get(code) : undefined) ?? (
    status === 0 ? 'Kết nối bị gián đoạn. Vui lòng kiểm tra mạng.' :
    status === 401 ? 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.' :
    status === 403 ? 'Bạn không có quyền thực hiện thao tác này.' :
    status === 404 ? 'Không tìm thấy thông tin ví hoặc yêu cầu nạp.' :
    status === 409 ? 'Dữ liệu đã thay đổi. Hãy kiểm tra lại trạng thái.' :
    status === 429 ? 'Bạn thao tác quá nhanh. Vui lòng chờ rồi thử lại.' :
    'Không thể xử lý yêu cầu ví lúc này. Vui lòng thử lại.'
  );
  const uncertain = status === 0 || (status !== null && status >= 500 && code !== 'wallet_not_ready') ||
    code === 'operation_outcome_unknown' || code === 'wallet_operation_conflict';
  return { status, code, message, uncertain };
}
