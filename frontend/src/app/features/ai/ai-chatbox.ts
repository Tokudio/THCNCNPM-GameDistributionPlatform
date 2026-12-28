import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { finalize, TimeoutError } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { AiChatApiService, ChatHistoryTurn, ChatReply, ChatSource, MAX_CHAT_HISTORY_TURNS } from './ai-chat-api.service';

interface ChatTurn {
  question: string;
  reply?: ChatReply;
}

const guideRoutes = new Set([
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
]);
const gameRoute = /^\/store\/games\/[\da-f]{8}(?:-[\da-f]{4}){3}-[\da-f]{12}$/i;

@Component({
  selector: 'app-ai-chatbox',
  imports: [FormsModule, RouterLink],
  templateUrl: './ai-chatbox.html',
  styleUrl: './ai-chatbox.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class AiChatbox {
  private readonly api = inject(AiChatApiService);
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);
  protected readonly isAdmin = computed(() => this.auth.currentUser()?.roles.includes('Admin') === true);
  protected readonly turns = signal<ChatTurn[]>([]);
  protected readonly question = signal('');
  protected readonly busy = signal(false);
  protected readonly error = signal('');
  protected readonly maxTurns = 8;
  protected readonly full = computed(() => this.turns().length >= this.maxTurns);
  protected readonly canSend = computed(() =>
    !this.busy() && !this.full() && this.question().trim().length >= 2 && this.question().length <= 500,
  );
  protected readonly suggestions = [
    { icon: '♟', text: 'Gợi ý cho tôi game chiến thuật' },
    { icon: '⇄', text: 'So sánh Tiny Tactics và Midnight Signal' },
    { icon: '↺', text: 'Chính sách hoàn tiền như thế nào?' },
    { icon: '◈', text: 'Có thanh toán VNPay và Ví không?' },
  ];

  protected open(dialog: HTMLDialogElement): void {
    dialog.showModal();
  }

  protected sendSuggestion(text: string): void {
    if (this.busy() || this.full()) return;
    this.question.set(text);
    this.send();
  }

  protected keydown(event: Event): void {
    if (!(event instanceof KeyboardEvent) || event.key !== 'Enter' || event.shiftKey || event.isComposing) return;
    event.preventDefault();
    this.send();
  }

  protected reset(): void {
    if (this.busy()) return;
    this.turns.set([]);
    this.question.set('');
    this.error.set('');
  }

  protected send(): void {
    if (!this.canSend()) return;
    const question = this.question().trim();
    const history = this.buildHistory();
    this.turns.update(turns => [...turns, { question }]);
    this.question.set('');
    this.error.set('');
    this.busy.set(true);
    this.api.ask(question, history).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.busy.set(false)),
    ).subscribe({
      next: reply => {
        if (typeof reply?.answer !== 'string' || !Array.isArray(reply.sources)) {
          this.error.set('Phản hồi AI không hợp lệ. Vui lòng thử lại.');
          return;
        }
        const safe = { answer: reply.answer, sources: reply.sources.filter(source => this.safeSource(source)) };
        this.turns.update(turns => [...turns.slice(0, -1), { question, reply: safe }]);
      },
      error: (error: unknown) => this.error.set(this.errorMessage(error)),
    });
  }

  private buildHistory(): ChatHistoryTurn[] {
    return this.turns()
      .filter((turn): turn is ChatTurn & { reply: ChatReply } => !!turn.reply)
      .slice(-MAX_CHAT_HISTORY_TURNS)
      .map(turn => ({
        question: turn.question,
        answer: turn.reply.answer,
        sources: turn.reply.sources.map(source => ({
          title: source.title,
          url: source.url,
          sourceType: source.sourceType,
        })),
      }));
  }

  private safeSource(source: ChatSource | null): boolean {
    if (!source || typeof source.title !== 'string' || typeof source.url !== 'string') return false;
    if (source.title.trim().length === 0 || source.url !== source.url.trim()) return false;
    return (
      (source.sourceType === 'Game' && gameRoute.test(source.url)) ||
      (source.sourceType === 'Guide' && guideRoutes.has(source.url))
    );
  }

  private errorMessage(error: unknown): string {
    const timeout = 'Trợ lý phản hồi quá lâu. Vui lòng thử lại.';
    const unavailable = 'Dịch vụ AI tạm thời không khả dụng. Vui lòng thử lại sau.';
    if (error instanceof TimeoutError) return timeout;
    if (!(error instanceof HttpErrorResponse)) return unavailable;
    if (error.status === 0) return 'Không kết nối được với trợ lý AI. Vui lòng kiểm tra kết nối mạng.';

    switch (error.error?.code) {
      case 'ai_not_configured':
        return 'Trợ lý AI chưa được cấu hình.';
      case 'ai_index_empty':
        return 'Trợ lý AI chưa có dữ liệu tri thức. Vui lòng thử lại sau khi hệ thống được lập chỉ mục.';
      case 'ai_private_message':
        return 'Vui lòng bỏ email, token hoặc khóa API khỏi câu hỏi.';
      case 'ai_invalid_history':
        return 'Lịch sử hội thoại gửi kèm không hợp lệ. Bạn có thể tiếp tục đặt câu hỏi mới hoặc xóa hội thoại để bắt đầu lại.';
      case 'ai_provider_credentials':
        return 'Trợ lý AI chưa thể xác thực với nhà cung cấp. Vui lòng thử lại sau.';
      case 'ai_provider_access':
        return 'Dịch vụ AI hiện chưa được cấp quyền truy cập. Vui lòng thử lại sau.';
      case 'ai_provider_model':
        return 'Mô hình AI tạm thời không khả dụng. Vui lòng thử lại sau.';
      case 'ai_provider_unavailable':
      case 'ai_provider_response':
        return unavailable;
      case 'ai_provider_rate_limit':
        return 'Dịch vụ AI đang giới hạn yêu cầu. Vui lòng thử lại sau.';
      case 'ai_provider_timeout':
      case 'ai_request_timeout':
        return timeout;
    }
    if (error.status === 429) return 'Đã đạt giới hạn lượt hỏi AI. Vui lòng thử lại sau.';
    if (error.status === 504) return timeout;
    return unavailable;
  }
}
