export enum SupportConversationStatus {
  Open = 0,
  Resolved = 1,
}

export enum SupportSenderRole {
  User = 0,
  Admin = 1,
}

export interface SupportMessage {
  id: string;
  conversationId: string;
  senderId: string;
  senderRole: SupportSenderRole;
  senderName: string;
  content: string;
  createdAt: string;
}

export interface SupportConversationSummary {
  id: string;
  userId: string;
  userDisplayName: string;
  userEmail: string;
  status: SupportConversationStatus;
  lastMessagePreview: string;
  lastMessageAt: string;
  unreadCount: number;
  userLastReadAt: string | null;
  adminLastReadAt: string | null;
  createdAt: string;
  updatedAt: string;
}

export interface SupportConversationDetail {
  id: string;
  userId: string;
  status: SupportConversationStatus;
  lastMessagePreview: string;
  lastMessageAt: string;
  unreadCount: number;
  userLastReadAt: string | null;
  adminLastReadAt: string | null;
  hasMoreMessages: boolean;
  messages: SupportMessage[];
}

export interface SupportMessagesPage {
  conversationId: string;
  status: SupportConversationStatus;
  hasMore: boolean;
  messages: SupportMessage[];
}

export type SupportConnectionState = 'disconnected' | 'connecting' | 'connected' | 'reconnecting' | 'offline';

