import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { toSignal } from '@angular/core/rxjs-interop';
import { catchError, combineLatest, map, of, startWith, Subject, switchMap } from 'rxjs';
import { Page } from '../../../core/models/game-store.models';
import { RefundRequest, RefundRequestStatus } from '../../../core/models/refund.models';
import { AdminPendingStore } from '../../../core/services/admin-pending.store';
import { RefundService } from '../../../core/services/refund.service';
import { formatMoney, storeError } from '../../store/store-presentation';

type AdminRefundsState =
  | { kind: 'loading' }
  | { kind: 'ready'; data: Page<RefundRequest> }
  | { kind: 'error'; message: string };

const PAGE_SIZE = 20;

@Component({
  imports: [DatePipe],
  templateUrl: './admin-refunds.html',
  styleUrl: './admin-refunds.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminRefundsPage {
  private readonly refunds = inject(RefundService);
  private readonly pendingStore = inject(AdminPendingStore);
  private readonly refreshTrigger = new Subject<void>();

  protected readonly statusEnum = RefundRequestStatus;
  protected readonly money = formatMoney;
  protected readonly statusFilter = signal<RefundRequestStatus | null>(null);
  protected readonly searchInput = signal('');
  protected readonly activeSearch = signal('');
  protected readonly pageNumber = signal(1);
  protected readonly notes = signal<Record<string, string>>({});
  protected readonly busyId = signal<string | null>(null);
  protected readonly feedback = signal<{ kind: 'success' | 'error'; text: string } | null>(null);

  protected readonly filters: ReadonlyArray<{ label: string; value: RefundRequestStatus | null }> = [
    { label: 'Tất cả', value: null },
    { label: 'Chờ duyệt', value: RefundRequestStatus.Pending },
    { label: 'Đã duyệt', value: RefundRequestStatus.Approved },
    { label: 'Từ chối', value: RefundRequestStatus.Rejected },
  ];

  private readonly queryStream = new Subject<{ page: number; status: RefundRequestStatus | null; search: string }>();

  protected readonly state = toSignal(
    combineLatest([
      this.queryStream.pipe(startWith({ page: 1, status: null as RefundRequestStatus | null, search: '' })),
      this.refreshTrigger.pipe(startWith(undefined)),
    ]).pipe(
      switchMap(([q]) =>
        this.refunds.listAdmin(q.page, PAGE_SIZE, q.status, q.search).pipe(
          map(data => ({ kind: 'ready', data }) as const),
          catchError(error => of<AdminRefundsState>({ kind: 'error', message: storeError(error) })),
          startWith<AdminRefundsState>({ kind: 'loading' }),
        ),
      ),
    ),
    { requireSync: true },
  );

  protected selectStatus(status: RefundRequestStatus | null): void {
    this.statusFilter.set(status);
    this.pageNumber.set(1);
    this.emitQuery();
  }

  protected applySearch(event?: Event): void {
    event?.preventDefault();
    this.activeSearch.set(this.searchInput().trim());
    this.pageNumber.set(1);
    this.emitQuery();
  }

  protected clearSearch(): void {
    this.searchInput.set('');
    this.activeSearch.set('');
    this.pageNumber.set(1);
    this.emitQuery();
  }

  protected changePage(page: number): void {
    if (page < 1) return;
    this.pageNumber.set(page);
    this.emitQuery();
  }

  protected refresh(): void {
    this.feedback.set(null);
    this.refreshTrigger.next();
  }

  protected noteFor(id: string): string {
    return this.notes()[id] ?? '';
  }

  protected setNote(id: string, value: string): void {
    this.notes.update(current => ({ ...current, [id]: value }));
  }

  protected approve(item: RefundRequest): void {
    if (this.busyId()) return;
    const note = this.noteFor(item.id).trim();
    this.busyId.set(item.id);
    this.feedback.set(null);
    this.refunds.approve(item.id, note || null).subscribe({
      next: () => {
        this.busyId.set(null);
        this.feedback.set({
          kind: 'success',
          text: `Đã duyệt hoàn tiền ${this.money(item.amount, item.currency)} cho đơn ${item.orderCode}. Tiền đã được cộng vào Ví và trò chơi đã gỡ khỏi thư viện.`,
        });
        this.refreshTrigger.next();
        this.pendingStore.refresh();
      },
      error: error => {
        this.busyId.set(null);
        this.feedback.set({ kind: 'error', text: storeError(error) });
      },
    });
  }

  protected reject(item: RefundRequest): void {
    if (this.busyId()) return;
    const note = this.noteFor(item.id).trim();
    if (note.length < 5) {
      this.feedback.set({
        kind: 'error',
        text: 'Vui lòng nhập lý do từ chối hoàn tiền (tối thiểu 5 ký tự) vào ô ghi chú trước khi từ chối.',
      });
      return;
    }

    this.busyId.set(item.id);
    this.feedback.set(null);
    this.refunds.reject(item.id, note).subscribe({
      next: () => {
        this.busyId.set(null);
        this.feedback.set({
          kind: 'success',
          text: `Đã từ chối yêu cầu hoàn tiền cho đơn ${item.orderCode}. Trò chơi vẫn được giữ trong thư viện người dùng.`,
        });
        this.refreshTrigger.next();
        this.pendingStore.refresh();
      },
      error: error => {
        this.busyId.set(null);
        this.feedback.set({ kind: 'error', text: storeError(error) });
      },
    });
  }

  protected statusLabel(status: RefundRequestStatus): string {
    switch (status) {
      case RefundRequestStatus.Pending: return 'Chờ duyệt';
      case RefundRequestStatus.Approved: return 'Đã duyệt';
      case RefundRequestStatus.Rejected: return 'Từ chối';
    }
  }

  protected statusTone(status: RefundRequestStatus): string {
    switch (status) {
      case RefundRequestStatus.Pending: return 'pending';
      case RefundRequestStatus.Approved: return 'positive';
      case RefundRequestStatus.Rejected: return 'negative';
    }
  }

  private emitQuery(): void {
    this.queryStream.next({
      page: this.pageNumber(),
      status: this.statusFilter(),
      search: this.activeSearch(),
    });
  }
}

