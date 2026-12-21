import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';
import { timeout } from 'rxjs';
import { API_BASE } from '../../core/auth/auth-api';

export interface ChatSource {
  title: string;
  url: string;
  sourceType: 'Game' | 'Guide';
}

export interface ChatHistoryTurn {
  question: string;
  answer?: string;
  sources?: ChatSource[];
}

export interface ChatRequest {
  message: string;
  history?: ChatHistoryTurn[];
}

export interface ChatReply {
  answer: string;
  sources: ChatSource[];
}

export const MAX_CHAT_HISTORY_TURNS = 4;
const MAX_HISTORY_SOURCES_PER_TURN = 8;
const MAX_HISTORY_QUESTION_CHARS = 500;
const MAX_HISTORY_ANSWER_CHARS = 2000;
const MAX_HISTORY_SOURCE_TITLE_CHARS = 250;
const MAX_HISTORY_SOURCE_URL_CHARS = 300;
const MAX_HISTORY_TOTAL_CHARS = 11500;

function turnCharCount(turn: ChatHistoryTurn): number {
  let total = turn.question.length + (turn.answer?.length ?? 0);
  if (turn.sources) {
    for (const source of turn.sources) {
      total += source.title.length + source.url.length + source.sourceType.length;
    }
  }
  return total;
}

function sanitizeHistory(history?: readonly ChatHistoryTurn[]): ChatHistoryTurn[] {
  if (!history || history.length === 0) return [];

  const sanitized: ChatHistoryTurn[] = [];
  for (const turn of history) {
    if (!turn || typeof turn.question !== 'string') continue;
    const question = turn.question.trim().slice(0, MAX_HISTORY_QUESTION_CHARS);
    if (!question) continue;

    const sources: ChatSource[] = Array.isArray(turn.sources)
      ? turn.sources
          .filter(
            (source): source is ChatSource =>
              !!source &&
              typeof source.title === 'string' &&
              typeof source.url === 'string' &&
              (source.sourceType === 'Game' || source.sourceType === 'Guide'),
          )
          .slice(0, MAX_HISTORY_SOURCES_PER_TURN)
          .map(source => ({
            title: source.title.slice(0, MAX_HISTORY_SOURCE_TITLE_CHARS),
            url: source.url.slice(0, MAX_HISTORY_SOURCE_URL_CHARS),
            sourceType: source.sourceType,
          }))
      : [];

    const cleanTurn: ChatHistoryTurn =
      typeof turn.answer === 'string'
        ? { question, answer: turn.answer.slice(0, MAX_HISTORY_ANSWER_CHARS), sources }
        : { question, sources };

    sanitized.push(cleanTurn);
  }

  const recent = sanitized.slice(-MAX_CHAT_HISTORY_TURNS);
  let totalChars = recent.reduce((sum, turn) => sum + turnCharCount(turn), 0);
  while (recent.length > 1 && totalChars > MAX_HISTORY_TOTAL_CHARS) {
    const removed = recent.shift()!;
    totalChars -= turnCharCount(removed);
  }
  return recent;
}

@Injectable({ providedIn: 'root' })
export class AiChatApiService {
  private readonly http = inject(HttpClient);

  ask(message: string, history?: readonly ChatHistoryTurn[]) {
    const sanitizedHistory = sanitizeHistory(history);
    const body: ChatRequest = sanitizedHistory.length > 0
      ? { message, history: sanitizedHistory }
      : { message };
    // Leave room for the backend's bounded 38-second RAG deadline and proxy overhead.
    return this.http.post<ChatReply>(`${API_BASE}/ai/chat`, body).pipe(timeout(42000));
  }
}
