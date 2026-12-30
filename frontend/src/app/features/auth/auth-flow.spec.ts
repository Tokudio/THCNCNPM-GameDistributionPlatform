import { provideHttpClient, withInterceptors } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter, Router } from '@angular/router';
import { RouterTestingHarness } from '@angular/router/testing';
import { firstValueFrom, of } from 'rxjs';
import { HubConnectionState } from '@microsoft/signalr';
import { routes } from '../../app.routes';
import { AUTH_API } from '../../core/auth/auth-api';
import { authInterceptor } from '../../core/auth/auth.interceptor';
import { AuthService } from '../../core/auth/auth.service';
import { AdminPendingStore } from '../../core/services/admin-pending.store';
import { NotificationApiService } from '../../core/services/notification-api.service';
import { SUPPORT_HUB_FACTORY } from '../../core/services/support-chat.service';

const login = { email: 'new-player@example.com', password: 'StrongPass9!' };
const registration = { ...login, confirmPassword: login.password, displayName: 'New Player' };
const user = { id: 'test-account', email: login.email, displayName: registration.displayName, roles: ['User'] };
const credentials = () => ({
  accessToken: 'test.header.signature',
  tokenType: 'Bearer',
  expiresAt: new Date(Date.now() + 60_000).toISOString(),
});

describe('Authentication routes and forms', () => {
  let harness: RouterTestingHarness;
  let http: HttpTestingController;
  let router: Router;

  beforeEach(async () => {
    sessionStorage.clear();
    localStorage.clear();
    TestBed.configureTestingModule({
      providers: [
        provideRouter(routes), provideHttpClient(withInterceptors([authInterceptor])), provideHttpClientTesting(),
        { provide: AdminPendingStore, useValue: { counts: () => ({ pendingTopupsCount: 0, pendingRefundsCount: 0, openSupportConversationsCount: 0 }), refresh: () => undefined, setCounts: () => undefined } },
        { provide: NotificationApiService, useValue: { unreadCount: () => of({ count: 0 }), list: () => of({ items: [], nextCursor: null }) } },
        { provide: SUPPORT_HUB_FACTORY, useValue: () => ({ state: HubConnectionState.Disconnected, start: () => Promise.resolve(), stop: () => Promise.resolve(), on: () => undefined, onreconnecting: () => undefined, onreconnected: () => undefined, onclose: () => undefined }) },
      ],
    });
    http = TestBed.inject(HttpTestingController);
    router = TestBed.inject(Router);
    harness = await RouterTestingHarness.create();
  });

  afterEach(() => {
    vi.useRealTimers();
    http.verify();
    sessionStorage.clear();
    localStorage.clear();
  });

  const page = () => harness.routeNativeElement!;
  const submitButton = () => page().querySelector<HTMLButtonElement>('button[type=submit]')!;

  function enter(fields: Record<string, string>): void {
    for (const [field, value] of Object.entries(fields)) {
      const input = page().querySelector<HTMLInputElement>(`input[id="${field}"]`)!;
      input.value = value;
      input.dispatchEvent(new Event('input', { bubbles: true }));
      input.dispatchEvent(new Event('blur'));
    }
    harness.detectChanges();
  }

  function submit(): void {
    page().querySelector('form')!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    harness.detectChanges();
  }

  async function authenticate(): Promise<void> {
    const result = firstValueFrom(TestBed.inject(AuthService).login(login));
    http.expectOne(AUTH_API.login).flush(credentials());
    http.expectOne(AUTH_API.me).flush(user);
    await result;
  }

  async function waitForUrl(url: string): Promise<void> {
    await vi.waitFor(() => expect(router.url).toBe(url));
    harness.detectChanges();
  }

  it('returns to My Wishlist after login without submitting an Add', async () => {
    await harness.navigateByUrl('/wishlist');
    expect(router.parseUrl(router.url).queryParams['returnUrl']).toBe('/wishlist');
    enter(login);
    submit();
    http.expectOne(AUTH_API.login).flush(credentials());
    http.expectOne(AUTH_API.me).flush(user);
    await waitForUrl('/wishlist');
    const listing = await vi.waitFor(() => http.expectOne('/api/v1/wishlist/my?pageNumber=1&pageSize=12'));
    listing.flush({ items: [], pageNumber: 1, pageSize: 12, totalCount: 0, totalPages: 0 });
    http.expectNone(req => req.method === 'POST' && req.url.startsWith('/api/v1/wishlist/'));
  });

  it('registers without authenticating and signs in through /me to the protected returnUrl', async () => {
    await harness.navigateByUrl('/register?returnUrl=%2Fprofile%3Ffrom%3Dlogin');
    enter(registration);
    expect(submitButton().disabled).toBe(false);
    submit();
    const request = http.expectOne(AUTH_API.register);
    expect(submitButton().disabled).toBe(true);
    expect(submitButton().textContent).toContain('Đang tạo tài khoản');
    expect(page().querySelector('input#email')?.matches(':disabled')).toBe(true);
    expect(request.request.body).toEqual(registration);
    expect(request.request.headers.has('Authorization')).toBe(false);
    request.flush(user, { status: 201, statusText: 'Created' });

    await waitForUrl('/login?returnUrl=%2Fprofile%3Ffrom%3Dlogin');
    expect(page().textContent).toContain('Tài khoản đã sẵn sàng');
    http.expectNone(AUTH_API.me);
    expect(sessionStorage.length).toBe(0);

    enter(login);
    submit();
    const loginRequest = http.expectOne(AUTH_API.login);
    expect(submitButton().textContent).toContain('Đang đăng nhập');
    expect(page().querySelector('input#password')?.matches(':disabled')).toBe(true);
    loginRequest.flush(credentials());
    http.expectOne(AUTH_API.me).flush(user);
    await waitForUrl('/profile?from=login');
    expect(page().textContent).toContain('New Player');
    expect(page().textContent).toContain(login.email);
    expect(page().querySelector('.role')?.textContent).toContain('Người dùng');
  });

  it.each(['login', 'register'] as const)('reports throttling on %s without retrying or authenticating', async action => {
    await harness.navigateByUrl('/' + action);
    enter(action === 'login' ? login : registration);
    submit();
    http.expectOne(AUTH_API[action]).flush(null, {
      status: 429, statusText: 'Too Many Requests', headers: { 'Retry-After': '45' },
    });
    harness.detectChanges();
    const message = page().querySelector('[role=alert]')?.textContent;
    expect(message).toContain('Bạn đã gửi quá nhiều yêu cầu.');
    expect(message).toContain('45 giây');
    http.expectNone(AUTH_API[action]);
    http.expectNone(AUTH_API.me);
    expect(submitButton().disabled).toBe(false);
  });

  it('validates required fields, email, Identity password, display name and confirmation', async () => {
    await harness.navigateByUrl('/register');
    enter({ email: 'invalid', password: 'weak', confirmPassword: 'different', displayName: ' ' });
    expect(submitButton().disabled).toBe(true);
    expect(page().textContent).toContain('Vui lòng nhập tên hiển thị.');
    expect(page().textContent).toContain('Địa chỉ email không hợp lệ.');
    expect(page().textContent).toContain('Tối thiểu 8 ký tự');
    expect(page().textContent).toContain('Mật khẩu xác nhận không khớp.');
    enter({ displayName: 'a'.repeat(101) });
    expect(page().textContent).toContain('Tên hiển thị tối đa 100 ký tự.');
    submit();
    http.expectNone(AUTH_API.register);
  });

  it('shows safe per-field messages for ValidationProblemDetails and duplicate email', async () => {
    await harness.navigateByUrl('/register');
    enter(registration);
    submit();
    http.expectOne(AUTH_API.register).flush(
      { errors: { DisplayName: ['Private detail'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    harness.detectChanges();
    expect(page().querySelector('#displayName-message')?.textContent).toContain('Kiểm tra lại tên hiển thị');
    expect(page().textContent).not.toContain('Private detail');
    enter({ displayName: 'Another Player' });
    submit();
    http.expectOne(AUTH_API.register).flush(null, { status: 409, statusText: 'Conflict' });
    harness.detectChanges();
    expect(page().querySelector('#email-message')?.textContent).toContain('đã được sử dụng');
    expect(submitButton().disabled).toBe(true);
  });

  it.each(['wrong password', 'unknown account', 'inactive account'])(
    'displays the same login message for %s',
    async () => {
      await harness.navigateByUrl('/login');
      enter(login);
      submit();
      http.expectOne(AUTH_API.login).flush(
        { detail: 'Internal account information' },
        { status: 401, statusText: 'Unauthorized' },
      );
      harness.detectChanges();
      expect(page().querySelector('[role=alert]')?.textContent).toContain('Địa chỉ email hoặc mật khẩu không chính xác.');
      expect(page().textContent).not.toContain('Internal account information');
      expect(router.url).toBe('/login');
      http.expectNone(AUTH_API.me);
    },
  );

  it('shows login validation, generic server and generic network errors', async () => {
    await harness.navigateByUrl('/login');
    enter(login);
    submit();
    http.expectOne(AUTH_API.login).flush(
      { errors: { Email: ['Validation message'] } },
      { status: 400, statusText: 'Bad Request' },
    );
    harness.detectChanges();
    expect(page().querySelector('#email-message')?.textContent).toContain('Kiểm tra lại địa chỉ email');

    enter({ email: 'updated@example.com' });
    submit();
    http.expectOne(AUTH_API.login).flush(
      { detail: 'Database host information' },
      { status: 500, statusText: 'Server Error' },
    );
    harness.detectChanges();
    expect(page().querySelector('[role=alert]')?.textContent).toContain('Không thể đăng nhập lúc này');
    expect(page().textContent).not.toContain('Database host information');

    submit();
    http.expectOne(AUTH_API.login).error(new ProgressEvent('error'));
    harness.detectChanges();
    expect(page().querySelector('[role=alert]')?.textContent).toContain('Không thể đăng nhập lúc này');
  });

  it('rejects a whitespace-only login password before sending a request', async () => {
    await harness.navigateByUrl('/login');
    enter({ email: login.email, password: '   ' });
    expect(submitButton().disabled).toBe(true);
    expect(page().querySelector('#password-message')?.textContent).toContain('Vui lòng nhập mật khẩu.');
    submit();
    http.expectNone(AUTH_API.login);
  });

  it('redirects a guest from a protected route and redirects a signed-in user away from Login', async () => {
    await harness.navigateByUrl('/profile');
    expect(router.url).toBe('/login?returnUrl=%2Fprofile');
    await authenticate();
    await harness.navigateByUrl('/register');
    expect(router.url).toBe('/profile');
  });

  it('blocks an expired session when navigating before the expiration timer runs', async () => {
    await authenticate();
    const now = vi.spyOn(Date, 'now').mockReturnValue(Date.now() + 90_000);
    try {
      await harness.navigateByUrl('/profile');
      expect(router.url).toBe('/login?returnUrl=%2Fprofile');
      expect(page().textContent).toContain('Your session expired');
      expect(sessionStorage.length).toBe(0);
    } finally {
      now.mockRestore();
    }
  });

  it('ignores an external returnUrl after login', async () => {
    await harness.navigateByUrl('/login?returnUrl=%2F%2Foutside.example%2F');
    enter(login);
    submit();
    http.expectOne(AUTH_API.login).flush(credentials());
    http.expectOne(AUTH_API.me).flush(user);
    await waitForUrl('/profile');
  });

  it.each([
    { roles: ['User'], destination: '/access-denied', heading: 'Không có quyền truy cập' },
    { roles: ['Admin'], destination: '/admin', heading: 'Tổng quan hệ thống' },
  ])('uses freshly fetched roles to navigate to $destination', async ({ roles, destination, heading }) => {
    await authenticate();
    const navigation = harness.navigateByUrl('/admin');
    const me = await vi.waitFor(() => http.expectOne(AUTH_API.me));
    me.flush({ ...user, roles });
    await navigation;
    if (roles.includes('Admin')) {
      http.expectOne('/api/v1/admin/dashboard/summary').flush({
        games: { total: 0, published: 0, draft: 0, archived: 0 }, totalCategories: 0,
        users: { total: 0, active: 0, inactive: 0 }, orders: { total: 0, pending: 0, paid: 0, cancelled: 0 },
        revenue: [], revenueStartDate: '2026-11-19', dailyRevenue: [], recentOrders: [],
      });
      harness.detectChanges();
    }
    expect(router.url).toBe(destination);
    expect(page().querySelector('h1')?.textContent).toBe(heading);
  });

  it('changes password visibility without changing form data', async () => {
    await harness.navigateByUrl('/login');
    enter(login);
    const input = page().querySelector<HTMLInputElement>('#password')!;
    const toggle = page().querySelector<HTMLButtonElement>('[aria-controls=password]')!;
    expect(page().querySelector<HTMLLabelElement>('label[for=password]')?.control).toBe(input);
    expect(input.type).toBe('password');
    expect(toggle.textContent?.trim()).toBe('Hiện');
    toggle.click();
    harness.detectChanges();
    expect(input.type).toBe('text');
    expect(input.value).toBe(login.password);
    expect(toggle.textContent?.trim()).toBe('Ẩn');
    expect(toggle.getAttribute('aria-label')).toBe('Ẩn mật khẩu');
  });

  it('renders pure-CSS Vietnamese brand showcase with no bitmap images on login and register', async () => {
    await harness.navigateByUrl('/login');
    expect(page().querySelector('img')).toBeNull();
    expect(page().querySelector('.auth-showcase h2')?.textContent).toContain('Trung tâm quản lý & khám phá trò chơi');
    expect(page().querySelectorAll('.feature-list li').length).toBe(3);
    expect(page().querySelector('.store-back')?.getAttribute('href')).toBe('/store');
    expect(page().querySelector('.store-back')?.textContent).toContain('Quay lại cửa hàng');
    expect(page().querySelector('.auth-switch a')?.getAttribute('href')).toBe('/register');

    await harness.navigateByUrl('/register');
    expect(page().querySelector('img')).toBeNull();
    expect(page().querySelector('.auth-showcase h2')?.textContent).toContain('Khởi tạo tài khoản người chơi');
    expect(page().querySelector('.auth-switch a')?.getAttribute('href')).toBe('/login');
  });

  it('supports Remember Me checkbox and Forgot Password link on login page', async () => {
    await harness.navigateByUrl('/login');
    expect(page().querySelector('a[href="/forgot-password"]')?.textContent).toContain('Quên mật khẩu?');

    enter(login);
    const checkbox = page().querySelector<HTMLInputElement>('#rememberMe')!;
    checkbox.click();
    harness.detectChanges();
    submit();

    const loginReq = http.expectOne(AUTH_API.login);
    expect(loginReq.request.body).toEqual({ ...login, rememberMe: true });
    loginReq.flush(credentials());
    http.expectOne(AUTH_API.me).flush(user);
    await waitForUrl('/profile');
    expect(localStorage.getItem('gamevault.auth')).not.toBeNull();
    expect(sessionStorage.getItem('gamevault.auth')).toBeNull();
  });

  it('completes the 2-step Forgot Password OTP flow with countdown and password validation', async () => {
    vi.useFakeTimers();
    await harness.navigateByUrl('/forgot-password');
    expect(page().querySelector('img')).toBeNull();
    expect(page().querySelector('.auth-showcase h2')?.textContent).toContain('Khôi phục quyền truy cập tài khoản');

    enter({ forgotEmail: login.email });
    submit();

    const forgotReq = http.expectOne({ method: 'POST', url: AUTH_API.forgotPassword });
    expect(forgotReq.request.body).toEqual({ email: login.email });
    forgotReq.flush({ message: 'Nếu email tồn tại trong hệ thống, mã OTP đặt lại mật khẩu đã được gửi.' });
    harness.detectChanges();

    expect(page().textContent).toContain(login.email);
    const resendBtn = [...page().querySelectorAll<HTMLButtonElement>('.link-btn')]
      .find(b => b.textContent?.includes('Gửi lại'))!;
    expect(resendBtn.disabled).toBe(true);
    expect(resendBtn.textContent).toContain('60s');

    vi.advanceTimersByTime(60_000);
    harness.detectChanges();
    expect(resendBtn.disabled).toBe(false);
    expect(resendBtn.textContent).toContain('Gửi lại mã');

    // Non-digits stripped from OTP and password strength validated
    const otpInput = page().querySelector<HTMLInputElement>('#otp')!;
    otpInput.value = '12ab3456';
    otpInput.dispatchEvent(new Event('input', { bubbles: true }));
    enter({ newPassword: 'weak', confirmNewPassword: 'other' });
    expect(otpInput.value).toBe('123456');
    expect(submitButton().disabled).toBe(true);

    enter({ newPassword: 'NewStrong!9', confirmNewPassword: 'NewStrong!9' });
    expect(submitButton().disabled).toBe(false);
    submit();

    const resetReq = http.expectOne({ method: 'POST', url: AUTH_API.resetPassword });
    expect(resetReq.request.body).toEqual({
      email: login.email,
      otp: '123456',
      newPassword: 'NewStrong!9',
    });
    resetReq.flush({ message: 'Đặt lại mật khẩu thành công. Bạn có thể đăng nhập bằng mật khẩu mới.' });
    harness.detectChanges();

    expect(page().textContent).toContain('Đặt lại mật khẩu thành công');
    expect(page().querySelector('a[href="/login"]')?.textContent).toContain('Quay lại đăng nhập');
  });

  it('updates display name on /profile and refreshes the authenticated user session', async () => {
    await authenticate();
    await harness.navigateByUrl('/profile');
    harness.detectChanges();

    const input = page().querySelector<HTMLInputElement>('#profile-display-name')!;
    expect(input.value).toBe('New Player');
    enter({ 'profile-display-name': 'A' });
    const forms = [...page().querySelectorAll<HTMLFormElement>('form.settings-form')];
    const saveProfileBtn = forms[0]!.querySelector<HTMLButtonElement>('button[type=submit]')!;
    expect(saveProfileBtn.disabled).toBe(true);
    expect(page().querySelector('#display-name-error')?.textContent).toContain('ít nhất 2 ký tự');

    enter({ 'profile-display-name': 'GameVault Pro' });
    expect(saveProfileBtn.disabled).toBe(false);
    forms[0]!.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    harness.detectChanges();

    const updateReq = http.expectOne({ method: 'PUT', url: AUTH_API.profile });
    expect(updateReq.request.body).toEqual({ displayName: 'GameVault Pro', rememberMe: false });
    expect(updateReq.request.headers.get('Authorization')).toBe('Bearer test.header.signature');
    const updatedToken = {
      accessToken: 'refreshed.profile.signature',
      tokenType: 'Bearer',
      expiresAt: new Date(Date.now() + 120_000).toISOString(),
    };
    updateReq.flush({
      user: { ...user, displayName: 'GameVault Pro' },
      token: updatedToken,
      message: 'Cập nhật tên hiển thị thành công.',
    });
    harness.detectChanges();

    expect(TestBed.inject(AuthService).currentUser()?.displayName).toBe('GameVault Pro');
    expect(TestBed.inject(AuthService).getAccessToken()).toBe('refreshed.profile.signature');
    expect(page().textContent).toContain('Cập nhật tên hiển thị thành công.');
  });

  it('changes password on /profile, validates mismatch/errors, resets form and updates JWT', async () => {
    await authenticate();
    await harness.navigateByUrl('/profile');
    harness.detectChanges();

    const forms = [...page().querySelectorAll<HTMLFormElement>('form.settings-form')];
    const passwordForm = forms[1]!;
    const submitPw = passwordForm.querySelector<HTMLButtonElement>('button[type=submit]')!;

    enter({
      'current-password': 'WrongPassword!1',
      'new-password': 'NewStrongPass!9',
      'confirm-new-password': 'Different!9',
    });
    expect(submitPw.disabled).toBe(true);
    expect(passwordForm.textContent).toContain('Mật khẩu xác nhận không khớp');

    enter({ 'confirm-new-password': 'NewStrongPass!9' });
    expect(submitPw.disabled).toBe(false);
    passwordForm.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    harness.detectChanges();

    const wrongReq = http.expectOne({ method: 'POST', url: AUTH_API.changePassword });
    expect(wrongReq.request.body).toEqual({
      currentPassword: 'WrongPassword!1',
      newPassword: 'NewStrongPass!9',
      rememberMe: false,
    });
    wrongReq.flush({ detail: 'Mật khẩu hiện tại không đúng.' }, { status: 400, statusText: 'Bad Request' });
    harness.detectChanges();
    expect(page().querySelector('[role=alert]')?.textContent).toContain('Mật khẩu hiện tại không đúng.');

    enter({ 'current-password': login.password });
    passwordForm.dispatchEvent(new Event('submit', { bubbles: true, cancelable: true }));
    harness.detectChanges();

    const okReq = http.expectOne({ method: 'POST', url: AUTH_API.changePassword });
    okReq.flush({
      user,
      token: {
        accessToken: 'post.password.signature',
        tokenType: 'Bearer',
        expiresAt: new Date(Date.now() + 120_000).toISOString(),
      },
      message: 'Đổi mật khẩu thành công.',
    });
    harness.detectChanges();

    expect(TestBed.inject(AuthService).getAccessToken()).toBe('post.password.signature');
    expect(page().textContent).toContain('Đổi mật khẩu thành công.');
    expect(page().querySelector<HTMLInputElement>('#current-password')?.value).toBe('');
    expect(page().querySelector<HTMLInputElement>('#new-password')?.value).toBe('');
    expect(page().querySelector<HTMLInputElement>('#confirm-new-password')?.value).toBe('');
  });
});
