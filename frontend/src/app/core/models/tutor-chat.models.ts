export type ChatRole = 'user' | 'assistant';

/** One turn of the conversation as the API expects it. */
export interface ChatMessageDto {
  role: ChatRole;
  content: string;
}

export interface SuggestedTutorDto {
  tutorId: string;
  name: string;
  hourlyRate: number;
  subjects: string[];
}

export interface TutorChatResponseDto {
  reply: string;
  suggestedTutors: SuggestedTutorDto[];
}

/** Mirrors the API's default TutorChat:MaxMessages; longer conversations are rejected with 400. */
export const MAX_CHAT_MESSAGES = 20;

/** Mirrors the API's default TutorChat:MaxMessageLength. */
export const MAX_CHAT_MESSAGE_LENGTH = 1000;
