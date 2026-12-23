namespace GameDistributionPlatform.Domain.Enums;

public enum WalletStatus { Active = 0, Frozen = 1 }
public enum WalletTopupStatus { Pending = 0, Approved = 1, Rejected = 2 }
public enum WalletTransactionType { TopupCredit = 0, PurchaseDebit = 1, VnPayCredit = 2, RefundCredit = 3 }
public enum WalletOperationType { CreateTopup = 0, ReviewTopup = 1, WalletCheckout = 2, CreateVnPay = 3, ConfirmVnPay = 4, RefundCredit = 5 }
public enum VnPayTopupStatus { Pending, Credited, Failed }
