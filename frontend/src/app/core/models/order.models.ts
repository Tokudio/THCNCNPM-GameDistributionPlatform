export enum OrderStatus { Pending, Paid, Cancelled, Refunded }
export enum PaymentStatus { Pending, Succeeded, Failed }
export enum PaymentMethod { Mock = 0, VnPay = 1, Wallet = 2 }
export enum MockPaymentOutcome { Success, Failure }

export interface OrderItem {
  gameId: string;
  gameTitle: string;
  coverImageUrl: string | null;
  categories: string[];
  unitPrice: string;
}

export interface Order {
  id: string;
  orderCode: string;
  status: OrderStatus;
  currency: string;
  createdAt: string;
  paidAt: string | null;
  originalAmount: string;
  discountAmount: string;
  totalAmount: string;
  items: OrderItem[];
  paymentStatus: PaymentStatus | null;
  paymentMessage: string | null;
  ownershipGranted: boolean;
  mockPaymentAvailable: boolean;
  paymentMethod?: PaymentMethod | null;
}

export interface OrderSummary {
  id: string;
  orderCode: string;
  status: OrderStatus;
  currency: string;
  createdAt: string;
  paidAt: string | null;
  originalAmount: string;
  discountAmount: string;
  totalAmount: string;
  paymentStatus: PaymentStatus | null;
  paymentMethod: PaymentMethod | null;
  gameId: string | null;
  gameTitle: string | null;
  coverImageUrl: string | null;
  canRequestRefund?: boolean;
  refundIneligibleReason?: string | null;
  refundStatus?: string | null;
  refundAdminNote?: string | null;
}

export interface MockPaymentResult {
  orderId: string;
  orderStatus: OrderStatus;
  paymentStatus: PaymentStatus;
  currency: string;
  amount: string;
  message: string;
}

export interface VnPayCreateResult {
  orderId: string;
  paymentId: string;
  paymentUrl: string;
  expiresAtUtc: string;
}

export interface VnPayConfirmResult {
  orderId: string;
  orderCode: string;
  orderStatus: OrderStatus;
  paymentStatus: PaymentStatus;
  currency: string;
  amount: string;
  ownershipGranted: boolean;
  alreadyProcessed: boolean;
  responseCode: string;
  transactionNo: string | null;
  message: string;
}
