import { DatePipe } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import {
  ChangeDetectionStrategy,
  Component,
  computed,
  DestroyRef,
  ElementRef,
  inject,
  signal,
  viewChild,
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute } from '@angular/router';
import { finalize } from 'rxjs';
import {
  SupportConversationStatus,
  SupportConversationSummary,
  SupportMessage,
  SupportSenderRole,
} from '../../../core/models/support.models';
import { AdminPendingStore } from '../../../core/services/admin-pending.store';
import { SupportChatService } from '../../../core/services/support-chat.service';

@Component({
  imports: [DatePipe, FormsModule],
  templateUrl: './admin-support.html',
  styleUrl: './admin-support.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AdminSupportPage {
  protected readonly support = inject(SupportChatService);
  private readonly route = inject(ActivatedRoute);
  private readonly pendingStore = inject(AdminPendingStore);
  private readonly destroyRef = inject(DestroyRef);
  private readonly messageFeed = viewChild<ElementRef<HTMLElement>>('messageFeed');
  private requestedConversationId: string | null = null;

  protected readonly statusEnum = SupportConversationStatus;
  protected readonly roleEnum = SupportSenderRole;

  protected readonly loadingList = signal(true);
  protected readonly loadingMessages = signal(false);
  protected readonly loadingMore = signal(false);
  protected readonly sending = signal(false);
  protected readonly updatingStatus = signal(false);
  protected readonly listError = signal('');
  protected readonly threadError = signal('');

  protected readonly search = signal('');
  protected readonly statusFilter = signal<SupportConversationStatus | null>(null);
  protected readonly conversations = signal<SupportConversationSummary[]>([]);
  protected readonly selectedId = signal<string | null>(null);
  protected readonly messages = signal<SupportMessage[]>([]);
  protected readonly hasMore = signal(false);
  protected readonly draft = signal('');

  protected readonly selectedConversation = computed(() => {
    const id = this.selectedId();
    return id ? this.conversations().find(item => item.id === id) ?? null : null;
  });

  protected readonly canSend = computed(() => {
    const trimmed = this.draft().trim();
    return !!this.selectedId() && !this.sending() && !this.loadingMessages() && trimmed.length > 0 && trimmed.length <= 2000;
  });

  protected readonly filters: ReadonlyArray<{ label: string; value: SupportConversationStatus | null }> = [
    { label: 'Tất cả', value: null },
    { label: 'Đang mở', value: SupportConversationStatus.Open },
    { label: 'Đã xử lý', value: SupportConversationStatus.Resolved },
  ];

  constructor() {
    this.requestedConversationId = this.route.snapshot.queryParamMap.get('conversationId');
    this.loadConversations();
    const releaseConnection = this.support.retainConnection();

    this.route.queryParamMap
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(params => {
        const targetId = params.get('conversationId');
        if (!targetId) return;
        this.requestedConversationId = targetId;
        if (this.loadingList() || this.selectedId() === targetId) return;
        const match = this.conversations().find(item => item.id === targetId);
        this.selectedId.set(targetId);
        this.draft.set('');
        this.requestedConversationId = null;
        this.loadMessages(targetId, match ? match.unreadCount > 0 : true);
      });

    this.support.conversationUpdated$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(summary => this.upsertConversation(summary));

    this.support.incomingMessage$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(message => {
        if (this.selectedId() !== message.conversationId) return;
        this.appendUniqueMessage(message);
        if (message.senderRole === SupportSenderRole.User) {
          this.support.markAdminRead(message.conversationId)
            .pipe(takeUntilDestroyed(this.destroyRef))
            .subscribe({ error: () => undefined });
        }
      });

    this.destroyRef.onDestroy(() => {
      releaseConnection();
    });
  }

  protected applyFilters(): void {
    this.loadConversations();
  }

  protected selectFilter(status: SupportConversationStatus | null): void {
    this.statusFilter.set(status);
    this.loadConversations();
  }

  protected selectConversation(conversation: SupportConversationSummary): void {
    if (this.selectedId() === conversation.id && this.messages().length > 0) return;
    this.selectedId.set(conversation.id);
    this.draft.set('');
    this.loadMessages(conversation.id, conversation.unreadCount > 0);
  }

  protected loadOlder(): void {
    const id = this.selectedId();
    const first = this.messages()[0];
    if (!id || !first || this.loadingMore() || !this.hasMore()) return;

    this.loadingMore.set(true);
    this.support.getAdminMessages(id, first.createdAt, 50).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.loadingMore.set(false)),
    ).subscribe({
      next: page => {
        if (this.selectedId() !== id) return;
        this.hasMore.set(page.hasMore);
        const existingIds = new Set(this.messages().map(m => m.id));
        const older = page.messages.filter(m => !existingIds.has(m.id));
        this.messages.update(current => [...older, ...current]);
      },
      error: (err: unknown) => this.threadError.set(this.extractError(err)),
    });
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key !== 'Enter' || event.shiftKey || event.isComposing) return;
    event.preventDefault();
    this.send();
  }

  protected send(): void {
    const id = this.selectedId();
    if (!id || !this.canSend()) return;
    const content = this.draft().trim();
    this.sending.set(true);
    this.threadError.set('');

    this.support.sendAdminMessage(id, content).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.sending.set(false)),
    ).subscribe({
      next: message => {
        this.draft.set('');
        this.appendUniqueMessage(message);
        const current = this.selectedConversation();
        if (current) {
          this.upsertConversation({
            ...current,
            lastMessagePreview: content.slice(0, 200),
            lastMessageAt: message.createdAt,
            unreadCount: 0,
          });
        }
      },
      error: (err: unknown) => this.threadError.set(this.extractError(err)),
    });
  }

  protected toggleStatus(): void {
    const current = this.selectedConversation();
    if (!current || this.updatingStatus()) return;
    const nextStatus = current.status === SupportConversationStatus.Open
      ? SupportConversationStatus.Resolved
      : SupportConversationStatus.Open;

    this.updatingStatus.set(true);
    this.threadError.set('');
    this.support.updateAdminStatus(current.id, nextStatus).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.updatingStatus.set(false)),
    ).subscribe({
      next: updated => {
        this.upsertConversation(updated);
        this.pendingStore.refresh();
      },
      error: (err: unknown) => this.threadError.set(this.extractError(err)),
    });
  }

  private loadConversations(): void {
    this.loadingList.set(true);
    this.listError.set('');
    this.support.getAdminConversations(1, 50, this.search(), this.statusFilter()).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.loadingList.set(false)),
    ).subscribe({
      next: page => {
        this.conversations.set(page.items);
        const requestedId = this.requestedConversationId;
        if (requestedId) {
          this.requestedConversationId = null;
          const requested = page.items.find(item => item.id === requestedId);
          this.selectedId.set(requestedId);
          this.loadMessages(requestedId, requested ? requested.unreadCount > 0 : true);
          return;
        }
        const activeId = this.selectedId();
        if (activeId && page.items.some(item => item.id === activeId)) {
          return;
        }
        const first = page.items[0] ?? null;
        this.selectedId.set(first?.id ?? null);
        if (first) {
          this.loadMessages(first.id, first.unreadCount > 0);
        } else {
          this.messages.set([]);
          this.hasMore.set(false);
        }
      },
      error: (err: unknown) => this.listError.set(this.extractError(err)),
    });
  }

  private loadMessages(conversationId: string, markRead: boolean): void {
    this.loadingMessages.set(true);
    this.threadError.set('');
    this.support.getAdminMessages(conversationId, undefined, 50).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.loadingMessages.set(false)),
    ).subscribe({
      next: page => {
        if (this.selectedId() !== conversationId) return;
        this.messages.set(page.messages);
        this.hasMore.set(page.hasMore);
        this.scrollToBottom();
        if (markRead) {
          this.conversations.update(list =>
            list.map(item => (item.id === conversationId ? { ...item, unreadCount: 0 } : item)));
          this.support.markAdminRead(conversationId)
            .pipe(takeUntilDestroyed(this.destroyRef))
            .subscribe({ error: () => undefined });
        }
      },
      error: (err: unknown) => this.threadError.set(this.extractError(err)),
    });
  }

  private upsertConversation(summary: SupportConversationSummary): void {
    const activeFilter = this.statusFilter();
    const searchTerm = this.search().trim().toLowerCase();
    const matchesStatus = activeFilter === null || summary.status === activeFilter;
    const matchesSearch = !searchTerm ||
      summary.userDisplayName.toLowerCase().includes(searchTerm) ||
      summary.userEmail.toLowerCase().includes(searchTerm) ||
      summary.lastMessagePreview.toLowerCase().includes(searchTerm);

    this.conversations.update(list => {
      const filtered = list.filter(item => item.id !== summary.id);
      if (!matchesStatus || !matchesSearch) return filtered;
      return [summary, ...filtered].sort((a, b) => Date.parse(b.lastMessageAt) - Date.parse(a.lastMessageAt));
    });
  }

  private appendUniqueMessage(message: SupportMessage): void {
    this.messages.update(list => (list.some(item => item.id === message.id) ? list : [...list, message]));
    this.scrollToBottom();
  }

  private scrollToBottom(): void {
    queueMicrotask(() => {
      const el = this.messageFeed()?.nativeElement;
      if (el) el.scrollTop = el.scrollHeight;
    });
  }

  private extractError(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      const detail = typeof error.error?.detail === 'string' ? error.error.detail : null;
      if (detail) return detail;
      if (error.status === 0) return 'Không thể kết nối máy chủ.';
    }
    return 'Đã xảy ra lỗi khi thao tác với hộp thư hỗ trợ.';
  }
}

