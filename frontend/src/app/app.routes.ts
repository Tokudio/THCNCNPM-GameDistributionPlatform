import { Routes } from '@angular/router';
import { authGuard, guestGuard, roleGuard, userSupportGuard } from './core/auth/auth.guards';

export const routes: Routes = [
  { path: '', pathMatch: 'full', redirectTo: 'store' },
  {
    path: 'store',
    title: 'Trang chủ | GameVault',
    data: { store: true, lang: 'vi' },
    loadComponent: () => import('./features/store/store-home/store-home').then(m => m.StoreHome),
  },
  {
    path: 'store/games',
    title: 'Khám phá tất cả trò chơi | GameVault',
    data: { store: true, lang: 'vi' },
    loadComponent: () => import('./features/store/game-catalog/game-catalog').then(m => m.GameCatalog),
  },
  {
    path: 'store/games/:id',
    title: 'Chi tiết trò chơi | GameVault',
    data: { store: true, lang: 'vi' },
    loadComponent: () => import('./features/store/game-detail/game-detail').then(m => m.GameDetail),
  },
  {
    path: 'checkout/vnpay-return',
    title: 'Kết quả thanh toán VNPay | GameVault',
    canActivate: [authGuard],
    data: { store: true, protected: true, lang: 'vi' },
    loadComponent: () => import('./features/checkout/vnpay-return/vnpay-return').then(m => m.VnPayReturn),
  },
  {
    path: 'checkout/:id/payment',
    title: 'Xác nhận thanh toán | GameVault',
    canActivate: [authGuard],
    data: { store: true, protected: true, confirm: true, lang: 'vi' },
    loadComponent: () => import('./features/checkout/order-checkout/order-checkout').then(m => m.OrderCheckout),
  },
  {
    path: 'checkout/:id/result',
    title: 'Kết quả thanh toán | GameVault',
    canActivate: [authGuard],
    data: { store: true, protected: true, lang: 'vi' },
    loadComponent: () => import('./features/checkout/payment-result/payment-result').then(m => m.PaymentResult),
  },
  {
    path: 'checkout/:id',
    title: 'Kiểm tra đơn hàng | GameVault',
    canActivate: [authGuard],
    data: { store: true, protected: true, lang: 'vi' },
    loadComponent: () => import('./features/checkout/order-checkout/order-checkout').then(m => m.OrderCheckout),
  },
  {
    path: '',
    loadComponent: () => import('./features/auth/auth-layout').then(m => m.AuthLayout),
    children: [
      {
        path: 'login',
        title: 'Đăng nhập | GameVault',
        canActivate: [guestGuard],
        loadComponent: () => import('./features/auth/login-page').then(m => m.LoginPage),
      },
      {
        path: 'register',
        title: 'Tạo tài khoản | GameVault',
        canActivate: [guestGuard],
        loadComponent: () => import('./features/auth/register-page').then(m => m.RegisterPage),
      },
      {
        path: 'forgot-password',
        title: 'Quên mật khẩu | GameVault',
        canActivate: [guestGuard],
        loadComponent: () => import('./features/auth/forgot-password-page').then(m => m.ForgotPasswordPage),
      },
    ],
  },
  {
    path: 'notifications',
    title: 'Thông báo | GameVault',
    canActivate: [authGuard],
    data: { store: true, protected: true, lang: 'vi' },
    loadComponent: () => import('./features/notifications/notification-page').then(m => m.NotificationPage),
  },
  {
    path: 'wishlist',
    title: 'Danh sách yêu thích | GameVault',
    canActivate: [authGuard],
    data: { store: true, protected: true, lang: 'vi' },
    loadComponent: () => import('./features/wishlist/my-wishlist/my-wishlist').then(m => m.MyWishlist),
  },
  {
    path: 'wallet',
    title: 'Ví của tôi | GameVault',
    canActivate: [authGuard],
    data: { store: true, protected: true, lang: 'vi' },
    loadComponent: () => import('./features/wallet/my-wallet/my-wallet').then(m => m.MyWallet),
  },
  {
    path: 'wallet/vnpay-return',
    title: 'Kết quả nạp ví VNPay | GameVault',
    canActivate: [authGuard],
    data: { store: true, protected: true, lang: 'vi' },
    loadComponent: () => import('./features/wallet/vnpay-return/wallet-vnpay-return').then(m => m.WalletVnPayReturn),
  },
  {
    path: 'wallet/topups/new',
    title: 'Yêu cầu nạp tiền | GameVault',
    canActivate: [authGuard],
    data: { store: true, protected: true, lang: 'vi' },
    loadComponent: () => import('./features/wallet/topup-form/topup-form').then(m => m.TopupForm),
  },
  {
    path: 'wallet/topups/:id',
    title: 'Chi tiết yêu cầu nạp | GameVault',
    canActivate: [authGuard],
    data: { store: true, protected: true, lang: 'vi' },
    loadComponent: () => import('./features/wallet/topup-detail/topup-detail').then(m => m.TopupDetail),
  },
  {
    path: 'orders',
    title: 'Lịch sử đơn hàng | GameVault',
    canActivate: [authGuard],
    data: { store: true, protected: true, lang: 'vi' },
    loadComponent: () => import('./features/orders/order-history/order-history').then(m => m.OrderHistory),
  },
  {
    path: 'support',
    title: 'Hỗ trợ trực tiếp | GameVault',
    canActivate: [authGuard, userSupportGuard],
    data: { store: true, protected: true, lang: 'vi' },
    loadComponent: () => import('./features/support/support-chat/support-chat').then(m => m.SupportChatPage),
  },
  {
    path: 'library',
    title: 'Thư viện của tôi | GameVault',
    canActivate: [authGuard],
    data: { store: true, protected: true, lang: 'vi' },
    loadComponent: () => import('./features/library/my-library/my-library').then(m => m.MyLibrary),
  },
  {
    path: 'library/:gameId',
    title: 'Trò chơi đã sở hữu | GameVault',
    canActivate: [authGuard],
    data: { store: true, protected: true, lang: 'vi' },
    loadComponent: () => import('./features/library/library-game-detail/library-game-detail').then(m => m.LibraryGameDetail),
  },
  {
    path: 'profile',
    title: 'Hồ sơ của tôi | GameVault',
    canActivate: [authGuard],
    data: { store: true, protected: true, lang: 'vi' },
    loadComponent: () => import('./features/profile/profile-page').then(m => m.ProfilePage),
  },
  {
    path: 'admin',
    data: { protected: true, admin: true },
    // Guard đọc role mới từ API khi chuyển màn hình quản trị.
    canActivateChild: [roleGuard('Admin')],
    loadComponent: () => import('./features/admin/admin-layout/admin-layout').then(m => m.AdminLayout),
    children: [
      {
        path: '', pathMatch: 'full', title: 'Tổng quan hệ thống | GameVault',
        loadComponent: () => import('./features/admin/dashboard/dashboard').then(m => m.Dashboard),
      },
      {
        path: 'games', title: 'Quản lý game | GameVault',
        loadComponent: () => import('./features/admin/games/game-list').then(m => m.GameList),
      },
      {
        path: 'games/new', title: 'Thêm game | GameVault',
        loadComponent: () => import('./features/admin/games/game-form').then(m => m.GameForm),
      },
      {
        path: 'games/:id/edit', title: 'Chỉnh sửa game | GameVault',
        loadComponent: () => import('./features/admin/games/game-form').then(m => m.GameForm),
      },
      {
        path: 'categories', title: 'Danh mục | GameVault',
        loadComponent: () => import('./features/admin/categories/category-page').then(m => m.CategoryPage),
      },
      {
        path: 'orders', title: 'Đơn hàng | GameVault',
        loadComponent: () => import('./features/admin/orders/order-list/order-list').then(m => m.OrderList),
      },
      {
        path: 'orders/:id', title: 'Chi tiết đơn hàng | GameVault',
        loadComponent: () => import('./features/admin/orders/order-detail/order-detail').then(m => m.OrderDetail),
      },
      {
        path: 'refunds', title: 'Quản lý hoàn tiền | GameVault',
        loadComponent: () => import('./features/admin/refunds/admin-refunds').then(m => m.AdminRefundsPage),
      },
      {
        path: 'wallet-topups', redirectTo: 'wallet/topups',
      },
      {
        path: 'wallet/topups', title: 'Quản lý nạp tiền | GameVault',
        loadComponent: () => import('./features/admin/wallet/admin-wallet-topups').then(m => m.AdminWalletTopups),
      },
      {
        path: 'wallet/topups/:id', title: 'Xử lý yêu cầu nạp | GameVault',
        data: { reviewWallet: true },
        loadComponent: () => import('./features/wallet/topup-detail/topup-detail').then(m => m.TopupDetail),
      },
      {
        path: 'users', title: 'Người dùng | GameVault',
        loadComponent: () => import('./features/admin/users/user-list/user-list').then(m => m.UserList),
      },
      {
        path: 'users/:id', title: 'Chi tiết người dùng | GameVault',
        loadComponent: () => import('./features/admin/users/user-detail/user-detail').then(m => m.UserDetail),
      },
      {
        path: 'support', title: 'Hỗ trợ trực tiếp | GameVault',
        loadComponent: () => import('./features/admin/support/admin-support').then(m => m.AdminSupportPage),
      },
    ],
  },
  {
    path: 'access-denied',
    title: 'Quyền truy cập tài khoản | GameVault',
    canActivate: [authGuard],
    data: { protected: true, lang: 'vi' },
    loadComponent: () => import('./features/profile/access-page').then(m => m.AccessPage),
  },
  { path: '**', redirectTo: 'login' },
];
