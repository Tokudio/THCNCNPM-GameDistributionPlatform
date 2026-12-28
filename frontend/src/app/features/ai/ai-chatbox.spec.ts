import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AiChatApiService, ChatHistoryTurn } from './ai-chat-api.service';
import { AiChatbox } from './ai-chatbox';

describe('GameVault AI Assistant', () => {
  const api = '/api/v1/ai/chat';

  function mount() {
    const fixture = TestBed.createComponent(AiChatbox);
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    const dialog = root.querySelector('dialog')!;
    dialog.showModal = vi.fn(() => { dialog.setAttribute('open', ''); });
    dialog.close = vi.fn(() => { dialog.removeAttribute('open'); });
    const input = root.querySelector('textarea')!;
    const enter = (value: string) => {
      input.value = value;
      input.dispatchEvent(new Event('input', { bubbles: true }));
      fixture.detectChanges();
    };
    return { fixture, root, dialog, enter, input, http: TestBed.inject(HttpTestingController) };
  }

  beforeEach(() => TestBed.configureTestingModule({
    providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
  }));
  afterEach(() => TestBed.inject(HttpTestingController).verify());

  it('opens a labelled panel with an empty state and closes it', () => {
    const { root, dialog, http } = mount();
    expect(dialog.hasAttribute('open')).toBe(false);
    root.querySelector<HTMLButtonElement>('.launcher')!.click();
    expect(dialog.hasAttribute('open')).toBe(true);
    expect(root.querySelector('#chat-title')?.textContent).toContain('Trợ lý AI GameVault');
    expect(root.querySelector('.launcher svg.chatbox-icon')).not.toBeNull();
    expect(root.querySelector('.header-avatar svg.chatbox-icon')).not.toBeNull();
    expect(root.querySelectorAll('.suggestions button')).toHaveLength(4);
    expect(root.querySelector('.empty')).not.toBeNull();
    expect(root.querySelector<HTMLButtonElement>('.send')!.disabled).toBe(true);
    root.querySelector<HTMLButtonElement>('.close')!.click();
    expect(dialog.hasAttribute('open')).toBe(false);
    http.expectNone(api);
  });

  it('handles Enter, preserves Shift+Enter and blocks repeat sends while loading', async () => {
    const { fixture, root, input, enter, http } = mount();
    await fixture.whenStable();
    enter('  Gợi ý game  ');
    const newline = new KeyboardEvent('keydown', { key: 'Enter', shiftKey: true, bubbles: true, cancelable: true });
    input.dispatchEvent(newline);
    expect(newline.defaultPrevented).toBe(false);
    http.expectNone(api);
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    fixture.detectChanges();
    expect(root.querySelector('[role=status]')?.textContent).toContain('Đang tìm thông tin');
    expect(root.querySelector<HTMLButtonElement>('.send')!.disabled).toBe(true);
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    const call = http.expectOne({ method: 'POST', url: api });
    expect(call.request.body).toEqual({ message: 'Gợi ý game' });
    call.flush({
      answer: '<b>Tiny Tactics</b>',
      sources: [
        { title: 'Tiny Tactics', url: '/store/games/a2e7ccdb-9d2f-48ab-9179-d3675f63e20d', sourceType: 'Game' },
        { title: 'Unsafe', url: 'https://unknown.example', sourceType: 'Game' },
      ],
    });
    fixture.detectChanges();
    expect(root.querySelector('.reply b')).toBeNull();
    expect(root.querySelector('.reply')?.textContent).toContain('<b>Tiny Tactics</b>');
    const sources = root.querySelectorAll<HTMLAnchorElement>('.sources a');
    expect(sources).toHaveLength(1);
    expect(sources[0].getAttribute('href')).toContain('/store/games/');
    expect(root.querySelector('.reply-avatar svg.chatbox-icon')).not.toBeNull();
  });

  it('sends quick suggestion immediately on click and displays typing indicator while waiting', async () => {
    const { fixture, root, http } = mount();
    await fixture.whenStable();

    const suggestionBtn = root.querySelector<HTMLButtonElement>('.suggestions button')!;
    const expectedText = suggestionBtn.querySelector('span:last-child')!.textContent!.trim();
    suggestionBtn.click();
    fixture.detectChanges();

    expect(root.querySelector('.typing-dots')).not.toBeNull();
    const req = http.expectOne({ method: 'POST', url: api });
    expect(req.request.body).toEqual({ message: expectedText });
    req.flush({
      answer: 'Bạn có thể thanh toán qua VNPay hoặc Ví của tôi.',
      sources: [{ title: 'Ví của tôi', url: '/wallet', sourceType: 'Guide' }],
    });
    fixture.detectChanges();

    expect(root.querySelector('.typing-dots')).toBeNull();
    expect(root.querySelector('.reply-avatar svg.chatbox-icon')).not.toBeNull();
    expect(root.querySelector('.sources a')?.textContent).toContain('↗');
  });

  it('renders provider configuration and rate errors without a fake answer', async () => {
    const { fixture, root, enter, input, http } = mount();
    await fixture.whenStable();
    const send = () => {
      enter('Game miễn phí');
      input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    };
    send();
    http.expectOne(api).flush({ code: 'ai_not_configured' }, { status: 503, statusText: 'Unavailable' });
    fixture.detectChanges();
    expect(root.querySelector('[role=alert]')?.textContent).toContain('Trợ lý AI chưa được cấu hình.');
    expect(root.querySelector('.reply')).toBeNull();
    send();
    http.expectOne(api).flush({}, { status: 429, statusText: 'Too Many Requests' });
    fixture.detectChanges();
    expect(root.querySelector('[role=alert]')?.textContent).toContain('giới hạn lượt hỏi');
  });

  it.each([
    [503, 'ai_index_empty', 'Trợ lý AI chưa có dữ liệu tri thức. Vui lòng thử lại sau khi hệ thống được lập chỉ mục.'],
    [502, 'ai_provider_unavailable', 'Dịch vụ AI tạm thời không khả dụng. Vui lòng thử lại sau.'],
    [503, 'ai_provider_credentials', 'Trợ lý AI chưa thể xác thực với nhà cung cấp. Vui lòng thử lại sau.'],
    [503, 'ai_provider_access', 'Dịch vụ AI hiện chưa được cấp quyền truy cập. Vui lòng thử lại sau.'],
    [503, 'ai_provider_model', 'Mô hình AI tạm thời không khả dụng. Vui lòng thử lại sau.'],
    [429, 'ai_provider_rate_limit', 'Dịch vụ AI đang giới hạn yêu cầu. Vui lòng thử lại sau.'],
    [504, 'ai_provider_timeout', 'Trợ lý phản hồi quá lâu. Vui lòng thử lại.'],
    [504, 'ai_request_timeout', 'Trợ lý phản hồi quá lâu. Vui lòng thử lại.'],
  ])('shows the right message for %s %s and preserves the question', async (status, code, message) => {
    const { fixture, root, enter, input, http } = mount();
    await fixture.whenStable();
    enter('Có game chiến thuật nào?');
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    http.expectOne(api).flush({ code, detail: 'credit_balance_exhausted' }, { status, statusText: 'Request failed' });
    fixture.detectChanges();

    expect(root.querySelector('[role=alert]')?.textContent).toBe(message);
    expect(root.querySelector('[role=status]')).toBeNull();
    expect(root.querySelector('.question')?.textContent).toBe('Có game chiến thuật nào?');
    expect(root.querySelector('.reply, .sources')).toBeNull();
    expect(root.textContent).not.toContain('credit_balance_exhausted');
  });

  it('distinguishes network failure from provider errors and allows another question', async () => {
    const { fixture, root, enter, input, http } = mount();
    await fixture.whenStable();
    enter('Câu hỏi trước khi mất mạng');
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
    http.expectOne(api).error(new ProgressEvent('error'));
    fixture.detectChanges();

    expect(root.querySelector('[role=alert]')?.textContent).toContain('kiểm tra kết nối mạng');
    expect(root.querySelector('[role=status]')).toBeNull();
    expect(root.querySelector('.question')?.textContent).toBe('Câu hỏi trước khi mất mạng');
    enter('Một câu hỏi khác');
    expect(root.querySelector<HTMLButtonElement>('.send')?.disabled).toBe(false);
  });

  it('waits for the bounded backend deadline, then cancels a stalled request and keeps the question', async () => {
    const { fixture, root, enter, input, http } = mount();
    await fixture.whenStable();
    vi.useFakeTimers();
    try {
      enter('Game Tiny Tactics có nội dung gì?');
      input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
      const request = http.expectOne(api);
      vi.advanceTimersByTime(26000);
      fixture.detectChanges();
      expect(root.querySelector('[role=status]')).not.toBeNull();
      expect(request.cancelled).toBe(false);
      vi.advanceTimersByTime(16000);
      fixture.detectChanges();
      expect(request.cancelled).toBe(true);
      expect(root.querySelector('[role=status]')).toBeNull();
      expect(root.querySelector('[role=alert]')?.textContent).toContain('phản hồi quá lâu');
      expect(root.querySelector('.question')?.textContent).toBe('Game Tiny Tactics có nội dung gì?');
    } finally {
      vi.useRealTimers();
    }
  });

  describe('Conversation History & Route Whitelist (Phase 17.3)', () => {
    const gameIdA = 'a2e7ccdb-9d2f-48ab-9179-d3675f63e20d';
    const gameIdB = 'b3f8ddec-0e30-49bc-a280-e4786f74f31e';

    function submitQuestion(
      fixture: ReturnType<typeof mount>['fixture'],
      enter: (value: string) => void,
      input: HTMLTextAreaElement,
      text: string,
    ) {
      enter(text);
      input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true, cancelable: true }));
      fixture.detectChanges();
    }

    it('omits history on first turn and sends exact 1 prior turn without current message on follow-up', async () => {
      const { fixture, enter, input, http } = mount();
      await fixture.whenStable();

      // Turn 1: No history
      submitQuestion(fixture, enter, input, 'Gợi ý cho tôi một game chiến thuật.');
      const firstReq = http.expectOne({ method: 'POST', url: api });
      expect(firstReq.request.body).toEqual({ message: 'Gợi ý cho tôi một game chiến thuật.' });
      expect('history' in firstReq.request.body).toBe(false);

      firstReq.flush({
        answer: 'Bạn có thể thử Tiny Tactics.',
        sources: [{ title: 'Tiny Tactics', url: `/store/games/${gameIdA}`, sourceType: 'Game' }],
      });
      fixture.detectChanges();

      // Turn 2: Sends 1 turn in history, excludes current question
      submitQuestion(fixture, enter, input, 'Giá của nó bao nhiêu?');
      const secondReq = http.expectOne({ method: 'POST', url: api });
      expect(secondReq.request.body).toEqual({
        message: 'Giá của nó bao nhiêu?',
        history: [
          {
            question: 'Gợi ý cho tôi một game chiến thuật.',
            answer: 'Bạn có thể thử Tiny Tactics.',
            sources: [{ title: 'Tiny Tactics', url: `/store/games/${gameIdA}`, sourceType: 'Game' }],
          },
        ],
      });
      secondReq.flush({
        answer: 'Tiny Tactics hiện có giá 80000.00 VND.',
        sources: [{ title: 'Tiny Tactics', url: `/store/games/${gameIdA}`, sourceType: 'Game' }],
      });
    });

    it('sends only the 4 most recent completed turns in chronological order when more than 4 turns exist', async () => {
      const { fixture, enter, input, http } = mount();
      await fixture.whenStable();

      for (let i = 1; i <= 5; i++) {
        submitQuestion(fixture, enter, input, `Câu hỏi số ${i}`);
        const req = http.expectOne({ method: 'POST', url: api });
        req.flush({
          answer: `Trả lời số ${i}`,
          sources: i % 2 === 0
            ? [{ title: 'Tiny Tactics', url: `/store/games/${gameIdA}`, sourceType: 'Game' }]
            : [],
        });
        fixture.detectChanges();
      }

      // Turn 6: UI stores 5 prior turns, but request must send only turns 2..5 (oldest -> newest)
      submitQuestion(fixture, enter, input, 'Câu hỏi số 6');
      const sixthReq = http.expectOne({ method: 'POST', url: api });
      expect(sixthReq.request.body.message).toBe('Câu hỏi số 6');
      expect(sixthReq.request.body.history).toEqual([
        {
          question: 'Câu hỏi số 2',
          answer: 'Trả lời số 2',
          sources: [{ title: 'Tiny Tactics', url: `/store/games/${gameIdA}`, sourceType: 'Game' }],
        },
        {
          question: 'Câu hỏi số 3',
          answer: 'Trả lời số 3',
          sources: [],
        },
        {
          question: 'Câu hỏi số 4',
          answer: 'Trả lời số 4',
          sources: [{ title: 'Tiny Tactics', url: `/store/games/${gameIdA}`, sourceType: 'Game' }],
        },
        {
          question: 'Câu hỏi số 5',
          answer: 'Trả lời số 5',
          sources: [],
        },
      ]);
      sixthReq.flush({ answer: 'Trả lời số 6', sources: [] });
    });

    it('maps empty sources cleanly and strips non-contract fields via AiChatApiService', () => {
      const apiService = TestBed.inject(AiChatApiService);
      const http = TestBed.inject(HttpTestingController);

      const dirtyHistory = [
        {
          question: 'So sánh Tiny Tactics và Iron Citadel',
          answer: 'Tiny Tactics rẻ hơn.',
          sources: [
            {
              title: 'Tiny Tactics',
              url: `/store/games/${gameIdA}`,
              sourceType: 'Game',
              extraField: 'should-not-be-sent',
              price: 999,
            } as unknown as ChatHistoryTurn['sources'] extends (infer T)[] | undefined ? T : never,
            {
              title: 'Iron Citadel',
              url: `/store/games/${gameIdB}`,
              sourceType: 'Game',
            },
          ],
          accessToken: 'secret-token-must-be-stripped',
          uiId: 42,
        } as unknown as ChatHistoryTurn,
        {
          question: 'Xin chào',
          answer: 'Chào bạn!',
          sources: [],
          metadata: { debug: true },
        } as unknown as ChatHistoryTurn,
      ];

      apiService.ask('Game nào rẻ hơn?', dirtyHistory).subscribe();

      const req = http.expectOne({ method: 'POST', url: api });
      expect(req.request.body).toEqual({
        message: 'Game nào rẻ hơn?',
        history: [
          {
            question: 'So sánh Tiny Tactics và Iron Citadel',
            answer: 'Tiny Tactics rẻ hơn.',
            sources: [
              { title: 'Tiny Tactics', url: `/store/games/${gameIdA}`, sourceType: 'Game' },
              { title: 'Iron Citadel', url: `/store/games/${gameIdB}`, sourceType: 'Game' },
            ],
          },
          {
            question: 'Xin chào',
            answer: 'Chào bạn!',
            sources: [],
          },
        ],
      });
      const rawJson = JSON.stringify(req.request.body);
      expect(rawJson).not.toContain('extraField');
      expect(rawJson).not.toContain('secret-token');
      expect(rawJson).not.toContain('uiId');
      expect(rawJson).not.toContain('metadata');
      req.flush({ answer: 'Tiny Tactics rẻ hơn.', sources: [] });
    });

    it('caps history sources per turn at 8 to stay within backend MaxSourcesPerTurn after large catalog replies', () => {
      const apiService = TestBed.inject(AiChatApiService);
      const http = TestBed.inject(HttpTestingController);

      const twelveSources = Array.from({ length: 12 }, (_, idx) => ({
        title: `Game ${idx + 1}`,
        url: `/store/games/00000000-0000-0000-0000-${String(idx + 1).padStart(12, '0')}`,
        sourceType: 'Game' as const,
      }));

      apiService
        .ask('Game nào đang miễn phí?', [
          { question: 'Cửa hàng có những game nào?', answer: '12 games', sources: twelveSources },
        ])
        .subscribe();

      const req = http.expectOne({ method: 'POST', url: api });
      expect(req.request.body.history).toHaveLength(1);
      expect(req.request.body.history[0].sources).toHaveLength(8);
      req.flush({ answer: 'Free games', sources: [] });
    });

    it('accepts all 12 verified guide routes and rejects admin, nonexistent, query strings, trailing slashes, and external URLs', async () => {
      const { fixture, root, enter, input, http } = mount();
      await fixture.whenStable();

      submitQuestion(fixture, enter, input, 'Hướng dẫn các trang trên GameVault');
      const req = http.expectOne({ method: 'POST', url: api });
      req.flush({
        answer: 'Các trang hợp lệ trên GameVault.',
        sources: [
          { title: 'Store Home', url: '/store', sourceType: 'Guide' },
          { title: 'Store', url: '/store/games', sourceType: 'Guide' },
          { title: 'Register', url: '/register', sourceType: 'Guide' },
          { title: 'Login', url: '/login', sourceType: 'Guide' },
          { title: 'Forgot Password', url: '/forgot-password', sourceType: 'Guide' },
          { title: 'Library', url: '/library', sourceType: 'Guide' },
          { title: 'Profile', url: '/profile', sourceType: 'Guide' },
          { title: 'Wishlist', url: '/wishlist', sourceType: 'Guide' },
          { title: 'Notifications', url: '/notifications', sourceType: 'Guide' },
          { title: 'Wallet', url: '/wallet', sourceType: 'Guide' },
          { title: 'Orders', url: '/orders', sourceType: 'Guide' },
          { title: 'Support', url: '/support', sourceType: 'Guide' },
          { title: 'Game Valid', url: `/store/games/${gameIdA}`, sourceType: 'Game' },
          // Must all be rejected:
          { title: 'Nonexistent Page', url: '/nonexistent', sourceType: 'Guide' },
          { title: 'Admin Root', url: '/admin', sourceType: 'Guide' },
          { title: 'Admin Orders', url: '/admin/orders', sourceType: 'Guide' },
          { title: 'Admin Games', url: '/admin/games', sourceType: 'Guide' },
          { title: 'Admin Users', url: '/admin/users', sourceType: 'Guide' },
          { title: 'Trailing Slash', url: '/store/', sourceType: 'Guide' },
          { title: 'Trailing Slash Profile', url: '/profile/', sourceType: 'Guide' },
          { title: 'Query String', url: '/profile?tab=security', sourceType: 'Guide' },
          { title: 'Game Query', url: `/store/games/${gameIdA}?ref=evil`, sourceType: 'Game' },
          { title: 'Game Slash', url: `/store/games/${gameIdA}/`, sourceType: 'Game' },
          { title: 'External URL', url: 'https://evil.example/profile', sourceType: 'Guide' },
          { title: 'Protocol Relative', url: '//evil.example/login', sourceType: 'Guide' },
          { title: 'JS Scheme', url: 'javascript:alert(1)', sourceType: 'Guide' },
          { title: 'Wrong Type', url: '/profile', sourceType: 'Game' },
        ],
      });
      fixture.detectChanges();

      const renderedHrefs = Array.from(root.querySelectorAll<HTMLAnchorElement>('.sources a')).map(
        a => a.getAttribute('href'),
      );
      expect(renderedHrefs).toEqual([
        '/store',
        '/store/games',
        '/register',
        '/login',
        '/forgot-password',
        '/library',
        '/profile',
        '/wishlist',
        '/notifications',
        '/wallet',
        '/orders',
        '/support',
        `/store/games/${gameIdA}`,
      ]);
    });

    it('handles ai_invalid_history and ai_private_message without crashing, wiping turns, or retrying infinitely', async () => {
      const { fixture, root, enter, input, http } = mount();
      await fixture.whenStable();

      // Turn 1 succeeds
      submitQuestion(fixture, enter, input, 'Giới thiệu Tiny Tactics');
      http.expectOne(api).flush({
        answer: 'Tiny Tactics là game chiến thuật.',
        sources: [{ title: 'Tiny Tactics', url: `/store/games/${gameIdA}`, sourceType: 'Game' }],
      });
      fixture.detectChanges();

      // Turn 2 returns 400 ai_invalid_history
      submitQuestion(fixture, enter, input, 'Giá của nó bao nhiêu?');
      http.expectOne(api).flush(
        { code: 'ai_invalid_history', detail: 'Internal validation stack trace' },
        { status: 400, statusText: 'Bad Request' },
      );
      fixture.detectChanges();

      expect(root.querySelector('[role=alert]')?.textContent).toContain('Lịch sử hội thoại gửi kèm không hợp lệ');
      expect(root.textContent).not.toContain('Internal validation stack trace');
      // Prior turns are preserved in UI (not wiped)
      expect(root.querySelectorAll('.question')).toHaveLength(2);
      expect(root.querySelectorAll('.reply')).toHaveLength(1);
      // No infinite retry occurred
      http.expectNone(api);

      // Turn 3 returns 400 ai_private_message
      submitQuestion(fixture, enter, input, 'Email của tôi là a@b.com');
      const thirdReq = http.expectOne(api);
      // Failed Turn 2 must NOT be included in history; only completed Turn 1 is sent
      expect(thirdReq.request.body.history).toHaveLength(1);
      expect(thirdReq.request.body.history[0].question).toBe('Giới thiệu Tiny Tactics');
      thirdReq.flush(
        { code: 'ai_private_message' },
        { status: 400, statusText: 'Bad Request' },
      );
      fixture.detectChanges();

      expect(root.querySelector('[role=alert]')?.textContent).toContain('Vui lòng bỏ email, token hoặc khóa API');
      expect(root.querySelectorAll('.question')).toHaveLength(3);
      http.expectNone(api);

      // Turn 4 recovers cleanly without re-sending rejected Turn 3 sensitive question
      submitQuestion(fixture, enter, input, 'Game nào đang miễn phí?');
      const fourthReq = http.expectOne(api);
      expect(JSON.stringify(fourthReq.request.body)).not.toContain('a@b.com');
      expect(fourthReq.request.body.history).toHaveLength(1);
      fourthReq.flush({ answer: 'Hiện có 2 game miễn phí.', sources: [] });
      fixture.detectChanges();

      expect(root.querySelector('[role=alert]')).toBeNull();
      expect(root.querySelectorAll('.reply')).toHaveLength(2);
    });
  });
});
