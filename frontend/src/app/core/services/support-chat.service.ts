import { HttpClient, HttpContext, HttpParams } from '@angular/common/http';
import { DestroyRef, effect, inject, Injectable, InjectionToken, signal } from '@angular/core';
import { HubConnection, HubConnectionBuilder, HubConnectionState, LogLevel } from '@microsoft/signalr';
import { Subject } from 'rxjs';
import { API_BASE, REQUIRES_AUTH, SUPPORT_HUB_URL } from '../auth/auth-api';
import { AuthService } from '../auth/auth.service';
import { Page } from '../models/game-store.models';
import {
  SupportConnectionState,
  SupportConversationDetail,
  SupportConversationStatus,
  SupportConversationSummary,
  SupportMessage,
  SupportMessagesPage,
} from '../models/support.models';

export interface SupportHubClient {
  readonly state: HubConnectionState;
  start(): Promise<void>;
  stop(): Promise<void>;
  on(methodName: string, newMethod: (...args: unknown[]) => void): void;
  onreconnecting(callback: (error?: Error) => void): void;
  onreconnected(callback: (connectionId?: string) => void): void;
  onclose(callback: (error?: Error) => void): void;
}

export const SUPPORT_HUB_FACTORY = new InjectionToken<(tokenFactory: () => string) => SupportHubClient>(
  'SUPPORT_HUB_FACTORY',
  {
    providedIn: 'root',
    factory: () => (tokenFactory: () => string): HubConnection =>
      new HubConnectionBuilder()
        .withUrl(SUPPORT_HUB_URL, { accessTokenFactory: tokenFactory })
        .withAutomaticReconnect([0, 2000, 5000, 10000])
        .configureLogging(LogLevel.Warning)
        .build(),
  },
);

@Injectable({ providedIn: 'root' })
export class SupportChatService {
  private readonly http = inject(HttpClient);
  private readonly auth = inject(AuthService);
  private readonly createHub = inject(SUPPORT_HUB_FACTORY);
  private readonly userBase = `${API_BASE}/support`;
  private readonly adminBase = `${API_BASE}/admin/support`;

  private readonly stateSignal = signal<SupportConnectionState>('disconnected');
  private readonly messageSubject = new Subject<SupportMessage>();
  private readonly conversationSubject = new Subject<SupportConversationSummary>();
  private readonly adminNotificationSubject = new Subject<void>();

  private connection: SupportHubClient | null = null;
  private connectedScope: symbol | null = null;
  private connectingPromise: Promise<void> | null = null;
  private activeConsumers = 0;

  readonly connectionState = this.stateSignal.asReadonly();
  readonly incomingMessage$ = this.messageSubject.asObservable();
  readonly conversationUpdated$ = this.conversationSubject.asObservable();
  readonly adminNotification$ = this.adminNotificationSubject.asObservable();

  constructor() {
    effect(() => {
      const scope = this.auth.verifiedSessionScope();
      if (!scope || (this.connectedScope && scope !== this.connectedScope)) {
        void this.disconnect();
      }
    });

    inject(DestroyRef).onDestroy(() => {
      void this.disconnect();
    });
  }

  async connect(): Promise<void> {
    const scope = this.auth.verifiedSessionScope();
    if (!scope || !this.auth.getAccessToken()) {
      this.stateSignal.set('disconnected');
      return;
    }

    if (this.connection && this.connectedScope === scope && this.connection.state === HubConnectionState.Connected) {
      this.stateSignal.set('connected');
      return;
    }

    if (this.connectingPromise && this.connectedScope === scope) {
      return this.connectingPromise;
    }

    await this.disconnect();

    let hub: SupportHubClient;
    try {
      hub = this.createHub(() => this.auth.getAccessToken() ?? '');
    } catch {
      this.stateSignal.set('offline');
      return;
    }
    this.connection = hub;
    this.connectedScope = scope;
    this.stateSignal.set('connecting');

    hub.on('ReceiveSupportMessage', (payload: unknown) => {
      if (this.connectedScope === scope && payload && typeof payload === 'object') {
        this.messageSubject.next(payload as SupportMessage);
      }
    });

    hub.on('ConversationUpdated', (payload: unknown) => {
      if (this.connectedScope === scope && payload && typeof payload === 'object') {
        this.conversationSubject.next(payload as SupportConversationSummary);
      }
    });

    hub.on('AdminNotificationReceived', () => {
      if (this.connectedScope === scope) {
        this.adminNotificationSubject.next();
      }
    });

    hub.onreconnecting(() => {
      if (this.connection === hub) this.stateSignal.set('reconnecting');
    });

    hub.onreconnected(() => {
      if (this.connection === hub) this.stateSignal.set('connected');
    });

    hub.onclose(() => {
      if (this.connection === hub) {
        this.stateSignal.set(this.auth.verifiedSessionScope() === scope ? 'offline' : 'disconnected');
      }
    });

    this.connectingPromise = hub.start()
      .then(() => {
        if (this.connection === hub) {
          this.stateSignal.set('connected');
        }
      })
      .catch(() => {
        if (this.connection === hub) {
          this.stateSignal.set('offline');
        }
      })
      .finally(() => {
        if (this.connection === hub) {
          this.connectingPromise = null;
        }
      });

    return this.connectingPromise;
  }

  retainConnection(): () => void {
    this.activeConsumers++;
    void this.connect();
    let released = false;
    return () => {
      if (released) return;
      released = true;
      this.activeConsumers = Math.max(0, this.activeConsumers - 1);
      if (this.activeConsumers === 0) {
        void this.disconnect();
      }
    };
  }

  async disconnect(): Promise<void> {
    const existing = this.connection;
    this.connection = null;
    this.connectedScope = null;
    this.connectingPromise = null;
    this.activeConsumers = 0;
    this.stateSignal.set('disconnected');
    if (existing) {
      try {
        await existing.stop();
      } catch {
        // Ignore teardown errors when socket is already closed.
      }
    }
  }

  getUserConversation(before?: string, limit = 50) {
    let params = new HttpParams().set('limit', String(limit));
    if (before) params = params.set('before', before);
    return this.http.get<SupportConversationDetail>(`${this.userBase}/conversation`, { ...this.options(), params });
  }

  sendUserMessage(content: string) {
    return this.http.post<SupportMessage>(`${this.userBase}/messages`, { content }, this.options());
  }

  markUserRead() {
    return this.http.post<void>(`${this.userBase}/conversation/read`, null, this.options());
  }

  getAdminConversations(
    pageNumber = 1,
    pageSize = 20,
    search = '',
    status: SupportConversationStatus | null = null,
  ) {
    let params = new HttpParams()
      .set('pageNumber', String(pageNumber))
      .set('pageSize', String(pageSize));
    if (search.trim()) params = params.set('search', search.trim());
    if (status !== null) params = params.set('status', String(status));
    return this.http.get<Page<SupportConversationSummary>>(`${this.adminBase}/conversations`, { ...this.options(), params });
  }

  getAdminMessages(conversationId: string, before?: string, limit = 50) {
    let params = new HttpParams().set('limit', String(limit));
    if (before) params = params.set('before', before);
    return this.http.get<SupportMessagesPage>(
      `${this.adminBase}/conversations/${encodeURIComponent(conversationId)}/messages`,
      { ...this.options(), params },
    );
  }

  sendAdminMessage(conversationId: string, content: string) {
    return this.http.post<SupportMessage>(
      `${this.adminBase}/conversations/${encodeURIComponent(conversationId)}/messages`,
      { content },
      this.options(),
    );
  }

  markAdminRead(conversationId: string) {
    return this.http.post<void>(
      `${this.adminBase}/conversations/${encodeURIComponent(conversationId)}/read`,
      null,
      this.options(),
    );
  }

  updateAdminStatus(conversationId: string, status: SupportConversationStatus) {
    return this.http.patch<SupportConversationSummary>(
      `${this.adminBase}/conversations/${encodeURIComponent(conversationId)}/status`,
      { status },
      this.options(),
    );
  }

  private options() {
    return { context: new HttpContext().set(REQUIRES_AUTH, true), timeout: 15_000 };
  }
}

