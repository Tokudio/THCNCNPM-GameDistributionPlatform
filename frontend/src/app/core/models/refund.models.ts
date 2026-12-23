export enum RefundRequestStatus {
  Pending = 0,
  Approved = 1,
  Rejected = 2,
}

export interface RefundRequest {
  id: string;
  orderId: string;
  orderCode: string;
  userId: string;
  userDisplayName: string;
  userEmail: string;
  gameId: string;
  gameTitle: string;
  coverImageUrl: string | null;
  amount: string;
  currency: string;
  reason: string;
  status: RefundRequestStatus;
  adminNote: string | null;
  reviewedByAdminId: string | null;
  reviewedAt: string | null;
  purchasedAt: string;
  createdAt: string;
  updatedAt: string;
}

