export enum WalletStatus { Active = 0, Frozen = 1 }
export enum WalletTopupStatus { Pending = 0, Approved = 1, Rejected = 2 }
export enum VnPayTopupStatus { Pending = 0, Credited = 1, Failed = 2 }
export enum WalletTransactionType { TopupCredit = 0, PurchaseDebit = 1, VnPayCredit = 2, RefundCredit = 3 }
export type WalletTopupChannel = 'Manual' | 'Vnpay';
export type WalletOperation = 'create-topup' | 'review-topup';

export interface WalletPage<T> {
  items: readonly T[];
  nextCursor: string | null;
}

export interface WalletSummary {
  exists: boolean;
  id: string | null;
  balance: string;
  currency: string;
  status: WalletStatus | null;
  updatedAtUtc: string | null;
  demoInstantTopupAvailable?: boolean;
  vnPayTopupAvailable?: boolean;
}

export interface WalletTransaction {
  id: string;
  sequence: string;
  type: WalletTransactionType;
  amount: string;
  balanceBefore: string;
  balanceAfter: string;
  topupRequestId: string | null;
  paymentId: string | null;
  vnPayTopupId?: string | null;
  postedAtUtc: string;
}

export interface WalletTopup {
  id: string;
  amount: string;
  currency: string;
  status: WalletTopupStatus;
  requestedAtUtc: string;
  reviewedAtUtc: string | null;
  rejectionReason: string | null;
  channel?: WalletTopupChannel;
  providerTransactionNo?: string | null;
  txnRef?: string | null;
}

export interface CreateWalletVnPayTopupResponse {
  topupId: string;
  txnRef: string;
  amount: string;
  currency: string;
  paymentUrl: string;
  expiresAtUtc: string;
}

export interface WalletVnPayConfirmResponse {
  topupId: string;
  txnRef: string;
  status: VnPayTopupStatus;
  amount: string;
  currency: string;
  balanceAfter: string | null;
  alreadyProcessed: boolean;
  responseCode: string;
  transactionNo: string | null;
  message: string;
}

export interface AdminWalletTopup {
  userId: string;
  reviewedByUserId: string | null;
  topup: WalletTopup;
  canReview?: boolean;
  allowSelfReview?: boolean;
}

export interface WalletReceipt {
  id: string;
  httpStatus: number;
  outcomeCode: string;
  completedAtUtc: string;
  topup: WalletTopup;
}

export interface WalletCheckoutReceipt {
  id: string;
  orderId: string;
  paymentId: string;
  walletTransactionId: string;
  amount: string;
  currency: string;
  balanceAfter: string;
  orderStatus: OrderStatus;
  paymentStatus: PaymentStatus;
  ownedGameId: string;
  completedAtUtc: string;
}

export interface CreateWalletTopup { amount: string; currency: 'VND' }
export type ReviewWalletTopup =
  | { decision: 'approve'; rejectionReason: null }
  | { decision: 'reject'; rejectionReason: string };

export interface WalletQuery {
  limit?: number;
  cursor?: string | null;
  status?: WalletTopupStatus | null;
}
import { OrderStatus, PaymentStatus } from './order.models';

