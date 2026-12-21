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
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import {
  SupportConversationDetail,
  SupportConversationStatus,
  SupportMessage,
  SupportSenderRole,
} from '../../../core/models/support.models';
import { SupportChatService } from '../../../core/services/support-chat.service';

@Component({
  imports: [DatePipe, FormsModule, RouterLink],
  templateUrl: './support-chat.html',
  styleUrl: './support-chat.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class SupportChatPage {
  protected readonly support = inject(SupportChatService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly messageFeed = viewChild<ElementRef<HTMLElement>>('messageFeed');

  protected readonly statusEnum = SupportConversationStatus;
  protected readonly roleEnum = SupportSenderRole;

  protected readonly loading = signal(true);
  protected readonly loadingMore = signal(false);
  protected readonly sending = signal(false);
  protected readonly error = signal('');
  protected readonly conversation = signal<SupportConversationDetail | null>(null);
  protected readonly messages = signal<SupportMessage[]>([]);
  protected readonly hasMore = signal(false);
  protected readonly draft = signal('');

  protected readonly canSend = computed(() => {
    const trimmed = this.draft().trim();
    return !this.loading() && !this.sending() && trimmed.length > 0 && trimmed.length <= 2000;
  });

  protected readonly connectionLabel = computed(() => {
    switch (this.support.connectionState()) {
      case 'connected':
        return 'Đang kết nối trực tiếp';
      case 'connecting':
        return 'Đang kết nối…';
      case 'reconnecting':
        return 'Đang kết nối lại…';
      case 'offline':
        return 'Chế độ ngoại tuyến (tự gửi qua máy chủ)';
      default:
        return 'Chưa kết nối';
    }
  });

  constructor() {
    this.loadInitial();
    void this.support.connect();

    this.support.incomingMessage$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(message => {
        const current = this.conversation();
        if (!current || message.conversationId !== current.id) return;
        this.appendUniqueMessage(message);
        if (message.senderRole === SupportSenderRole.Admin) {
          this.support.markUserRead().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({ error: () => undefined });
        }
      });

    this.support.conversationUpdated$
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe(summary => {
        const current = this.conversation();
        if (!current || summary.id !== current.id) return;
        this.conversation.set({
          ...current,
          status: summary.status,
          lastMessagePreview: summary.lastMessagePreview,
          lastMessageAt: summary.lastMessageAt,
          unreadCount: summary.unreadCount,
          userLastReadAt: summary.userLastReadAt,
          adminLastReadAt: summary.adminLastReadAt,
        });
      });

    this.destroyRef.onDestroy(() => {
      void this.support.disconnect();
    });
  }

  protected reload(): void {
    this.loadInitial();
    void this.support.connect();
  }

  protected loadOlder(): void {
    const first = this.messages()[0];
    if (!first || this.loadingMore() || !this.hasMore()) return;

    this.loadingMore.set(true);
    this.support.getUserConversation(first.createdAt, 50).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.loadingMore.set(false)),
    ).subscribe({
      next: detail => {
        this.hasMore.set(detail.hasMoreMessages);
        const existingIds = new Set(this.messages().map(m => m.id));
        const older = detail.messages.filter(m => !existingIds.has(m.id));
        this.messages.update(current => [...older, ...current]);
      },
      error: (err: unknown) => this.error.set(this.extractError(err)),
    });
  }

  protected onKeydown(event: KeyboardEvent): void {
    if (event.key !== 'Enter' || event.shiftKey || event.isComposing) return;
    event.preventDefault();
    this.send();
  }

  protected send(): void {
    if (!this.canSend()) return;
    const content = this.draft().trim();
    this.sending.set(true);
    this.error.set('');

    this.support.sendUserMessage(content).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.sending.set(false)),
    ).subscribe({
      next: message => {
        this.draft.set('');
        this.appendUniqueMessage(message);
        const current = this.conversation();
        if (current) {
          this.conversation.set({
            ...current,
            status: SupportConversationStatus.Open,
            lastMessageAt: message.createdAt,
          });
        }
      },
      error: (err: unknown) => this.error.set(this.extractError(err)),
    });
  }

  private loadInitial(): void {
    this.loading.set(true);
    this.error.set('');
    this.support.getUserConversation(undefined, 50).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.loading.set(false)),
    ).subscribe({
      next: detail => {
        this.conversation.set(detail);
        this.messages.set(detail.messages);
        this.hasMore.set(detail.hasMoreMessages);
        this.scrollToBottom();
        if (detail.unreadCount > 0) {
          this.support.markUserRead().pipe(takeUntilDestroyed(this.destroyRef)).subscribe({ error: () => undefined });
        }
      },
      error: (err: unknown) => this.error.set(this.extractError(err)),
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
      if (error.status === 0) return 'Không thể kết nối máy chủ hỗ trợ. Vui lòng thử lại.';
    }
    return 'Đã xảy ra lỗi khi tải hoặc gửi tin nhắn hỗ trợ.';
  }
}

