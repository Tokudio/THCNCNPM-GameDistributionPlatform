import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { AuthService } from '../../../core/auth/auth.service';
import { Review } from '../../../core/services/review-api.service';
import { GameReviews } from './game-reviews';

const root = '/api/v1/games/game-a/reviews';
const review: Review = {
  id: 'review-a', gameId: 'game-a', displayName: 'Player', rating: 5, comment: '<b>Great</b>',
  isMine: true, createdAtUtc: '2026-12-15T00:00:00Z', updatedAtUtc: null,
};

describe('Game Reviews', () => {
  const session = signal<string | null>(null);
  const currentUser = signal<{ id: string; email: string; displayName: string; roles: string[] } | null>(null);
  let http: HttpTestingController;
  const byUrl = (url: string) => http.expectOne(request => request.url === url);
  const mount = (ownership = 'owned') => {
    const fixture = TestBed.createComponent(GameReviews);
    fixture.componentRef.setInput('gameId', 'game-a');
    fixture.componentRef.setInput('ownership', ownership);
    fixture.detectChanges();
    TestBed.tick();
    return fixture;
  };
  const flush = (mine: Review | null, rating = 0, path = root) => {
    byUrl(path).flush({ items: mine ? [mine] : [], totalPages: mine ? 1 : 0 });
    byUrl(path + '/summary').flush({ averageRating: rating, totalReviews: rating ? 1 : 0 });
    if (session()) byUrl(path + '/my').flush(mine, mine ? undefined : { status: 204, statusText: 'No Content' });
    TestBed.tick();
  };

  beforeEach(() => {
    session.set(null);
    currentUser.set(null);
    TestBed.configureTestingModule({ providers: [
      provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
      { provide: AuthService, useValue: { getAccessToken: session, currentUser } },
    ] });
    http = TestBed.inject(HttpTestingController);
  });
  afterEach(() => http.verify());

  it('shows loading, empty rating and sign-in guidance for guests', () => {
    const fixture = mount();
    const view = fixture.nativeElement as HTMLElement;
    expect(view.textContent).toContain('Đang tải đánh giá');
    flush(null);
    expect(view.textContent).toContain('Chưa có đánh giá');
    expect(view.textContent).toContain('Chưa có đánh giá nào. Hãy là người đầu tiên đánh giá game này!');
    expect(view.querySelector('[role="alert"]')).toBeNull();
    expect(view.querySelector('a')?.getAttribute('href')).toContain('returnUrl');
    expect(view.querySelector('form')).toBeNull();
  });

  it('shows an error and hides the form for a signed-in non-owner', () => {
    session.set('viewer');
    const view = mount('available').nativeElement as HTMLElement;
    byUrl(root).flush({}, { status: 500, statusText: 'Error' });
    byUrl(root + '/summary').flush({ averageRating: 0, totalReviews: 0 });
    byUrl(root + '/my').flush(null);
    TestBed.tick();
    expect(view.querySelector('[role="alert"]')).not.toBeNull();
    expect(view.textContent).toContain('Chưa có đánh giá');
    expect(view.textContent).toContain('Bạn cần sở hữu game');
    expect(view.querySelector('form')).toBeNull();
  });

  it('keeps public reviews and summary visible while a restored session retries its failed own review', () => {
    const fixture = mount();
    const view = fixture.nativeElement as HTMLElement;
    byUrl(root).flush({ items: [{ ...review, isMine: false }], totalPages: 1 });
    byUrl(root + '/summary').flush({ averageRating: 5, totalReviews: 1 });
    TestBed.tick();
    session.set('restored-session');
    TestBed.tick();
    http.expectNone(root + '/summary');
    byUrl(root).flush({ items: [review], totalPages: 1 });
    byUrl(root + '/my').flush(null, { status: 404, statusText: 'Not Found' });
    TestBed.tick();
    expect(view.textContent).toContain('5/5');
    expect(view.querySelector('article')?.textContent).toContain('Player');
    expect(view.textContent).toContain('Không tải được đánh giá của bạn.');
    expect(view.querySelector('form, dialog')).toBeNull();

    view.querySelector<HTMLButtonElement>('button')!.click();
    TestBed.tick();
    http.expectNone(request => request.url === root || request.url === root + '/summary');
    byUrl(root + '/my').flush(review);
    TestBed.tick();
    expect(view.textContent).toContain('Đánh giá của bạn');
    expect(view.textContent).toContain('Chỉnh sửa');
  });

  it('shows the list during summary failure and retries only the malformed response', () => {
    const fixture = mount();
    const view = fixture.nativeElement as HTMLElement;
    byUrl(root).flush({ items: [{ ...review, isMine: false }], totalPages: 1 });
    byUrl(root + '/summary').flush({ averageRating: 'invalid', totalReviews: 1 });
    TestBed.tick();
    expect(view.querySelector('article')?.textContent).toContain('Player');
    expect(view.textContent).toContain('Không tải được điểm đánh giá.');
    view.querySelector<HTMLButtonElement>('button')!.click();
    TestBed.tick();
    http.expectNone(request => request.url === root);
    byUrl(root + '/summary').flush({ averageRating: 5, totalReviews: 1 });
    TestBed.tick();
    expect(view.textContent).toContain('5/5');
    expect(view.querySelector('[role="alert"]')).toBeNull();
  });

  it('recovers from missing review routes after the updated backend serves both public endpoints', () => {
    const fixture = mount();
    const view = fixture.nativeElement as HTMLElement;
    for (const path of [root, root + '/summary']) byUrl(path).flush(null, { status: 404, statusText: 'Not Found' });
    TestBed.tick();
    expect(view.querySelectorAll('[role="alert"]')).toHaveLength(2);
    view.querySelectorAll<HTMLButtonElement>('button').forEach(button => button.click());
    TestBed.tick();
    flush(null);
    expect(view.textContent).toContain('Chưa có đánh giá nào. Hãy là người đầu tiên đánh giá game này!');
    expect(view.querySelector('[role="alert"]')).toBeNull();
  });

  it('creates, edits and deletes an owned review after confirmation', async () => {
    session.set('owner');
    const fixture = mount();
    const view = fixture.nativeElement as HTMLElement;
    const button = (label: string) => [...view.querySelectorAll('button')].find(b => b.textContent?.trim() === label)!;
    flush(null);
    await fixture.whenStable();
    view.querySelector<HTMLInputElement>('input[aria-label="5 sao"]')!.click();
    TestBed.tick();
    button('Gửi đánh giá').click();
    const created = http.expectOne({ url: root, method: 'POST' });
    expect(created.request.body).toEqual({ rating: 5, comment: null });
    created.flush(review, { status: 201, statusText: 'Created' });
    TestBed.tick();
    flush(review, 5);
    expect(view.textContent).toContain('5/5');
    expect(view.querySelector('article b')).toBeNull();
    expect(view.querySelector('article')?.textContent).toContain('<b>Great</b>');
    button('Chỉnh sửa').click();
    TestBed.tick();
    await fixture.whenStable();
    view.querySelector<HTMLInputElement>('input[aria-label="4 sao"]')!.click();
    TestBed.tick();
    button('Lưu').click();
    const edited = http.expectOne({ url: root + '/' + review.id, method: 'PUT' });
    expect(edited.request.body.rating).toBe(4);
    edited.flush({ ...review, rating: 4 });
    TestBed.tick();
    flush({ ...review, rating: 4 }, 4);
    expect(view.textContent).toContain('4/5');
    const dialog = view.querySelector('dialog')!;
    dialog.showModal = vi.fn();
    dialog.close = vi.fn();
    button('Xóa đánh giá').click();
    expect(dialog.showModal).toHaveBeenCalled();
    http.expectNone({ url: root + '/' + review.id, method: 'DELETE' });
    button('Xác nhận xóa').click();
    http.expectOne({ url: root + '/' + review.id, method: 'DELETE' }).flush(null);
    TestBed.tick();
    flush(null);
    expect(view.textContent).toContain('Chưa có đánh giá');
  });

  it('refreshes on duplicate and clears stale game and session state', async () => {
    session.set('owner');
    const fixture = mount();
    flush(null);
    await fixture.whenStable();
    const view = fixture.nativeElement as HTMLElement;
    view.querySelector<HTMLInputElement>('input[aria-label="5 sao"]')!.click();
    TestBed.tick();
    view.querySelector<HTMLButtonElement>('button[type="submit"]')!.click();
    http.expectOne({ url: root, method: 'POST' }).flush({}, { status: 409, statusText: 'Conflict' });
    TestBed.tick();
    flush(review, 5);
    expect(view.textContent).toContain('Bạn đã đánh giá trò chơi này');
    expect(view.querySelector('form')).toBeNull();
    fixture.componentRef.setInput('gameId', 'game-b');
    session.set(null);
    TestBed.tick();
    expect(view.textContent).not.toContain('Đánh giá của bạn');
    flush(null, 0, '/api/v1/games/game-b/reviews');
    expect(view.textContent).toContain('Đăng nhập');
  });

  it('allows Admin to hide and restore reviews with moderation badge and reason', () => {
    session.set('admin-token');
    currentUser.set({ id: 'admin-1', email: 'admin@example.test', displayName: 'Admin', roles: ['Admin'] });
    const fixture = mount('available');
    const view = fixture.nativeElement as HTMLElement;
    const otherReview: Review = { ...review, id: 'review-other', isMine: false };
    byUrl(root).flush({ items: [otherReview], totalPages: 1 });
    byUrl(root + '/summary').flush({ averageRating: 5, totalReviews: 1 });
    byUrl(root + '/my').flush(null, { status: 204, statusText: 'No Content' });
    TestBed.tick();
    fixture.detectChanges();

    const clickBtn = (text: string) => {
      const btn = [...view.querySelectorAll<HTMLButtonElement>('button')].find(b => b.textContent?.trim() === text)!;
      expect(btn).toBeTruthy();
      btn.click();
      TestBed.tick();
      fixture.detectChanges();
    };

    clickBtn('Ẩn đánh giá');
    const reasonInput = view.querySelector<HTMLInputElement>('.mod-form input')!;
    reasonInput.value = 'Spam quảng cáo';
    reasonInput.dispatchEvent(new Event('input', { bubbles: true }));
    TestBed.tick();
    clickBtn('Xác nhận ẩn');

    const hideReq = http.expectOne({ method: 'POST', url: '/api/v1/admin/reviews/review-other/hide' });
    expect(hideReq.request.body).toEqual({ reason: 'Spam quảng cáo' });
    const hiddenReview: Review = { ...otherReview, isHidden: true, moderationNote: 'Spam quảng cáo' };
    hideReq.flush(hiddenReview);
    TestBed.tick();

    byUrl(root).flush({ items: [hiddenReview], totalPages: 1 });
    byUrl(root + '/summary').flush({ averageRating: 0, totalReviews: 0 });
    byUrl(root + '/my').flush(null, { status: 204, statusText: 'No Content' });
    TestBed.tick();
    fixture.detectChanges();

    expect(view.textContent).toContain('Đã ẩn bởi quản trị viên');
    expect(view.textContent).toContain('Spam quảng cáo');

    clickBtn('Khôi phục');
    const restoreReq = http.expectOne({ method: 'POST', url: '/api/v1/admin/reviews/review-other/restore' });
    restoreReq.flush(otherReview);
    TestBed.tick();

    byUrl(root).flush({ items: [otherReview], totalPages: 1 });
    byUrl(root + '/summary').flush({ averageRating: 5, totalReviews: 1 });
    byUrl(root + '/my').flush(null, { status: 204, statusText: 'No Content' });
    TestBed.tick();
    fixture.detectChanges();

    expect(view.textContent).not.toContain('Đã ẩn bởi quản trị viên');
    expect(view.textContent).toContain('Ẩn đánh giá');
  });
});
