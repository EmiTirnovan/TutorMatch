import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterRenderEffect,
  computed,
  effect,
  inject,
  input,
  signal,
  viewChild
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { TutorChatService } from '../../../../core/services/tutor-chat.service';
import { AuthService } from '../../../../core/services/auth.service';
import {
  ChatMessageDto,
  chatStorageKey,
  ChatRole,
  MAX_CHAT_MESSAGES,
  MAX_CHAT_MESSAGE_LENGTH,
  SuggestedTutorDto
} from '../../../../core/models/tutor-chat.models';
import { SuggestedTutorCardComponent } from '../suggested-tutor-card/suggested-tutor-card.component';
import { SuggestedTutorsModalComponent } from '../suggested-tutors-modal/suggested-tutors-modal.component';

interface ChatEntry {
  role: ChatRole;
  content: string;
  tutors: SuggestedTutorDto[];
}

export const CHAT_ERROR_MESSAGES = {
  rateLimited: 'You sent too many messages in a minute. Wait a moment and try again.',
  unavailable: 'The assistant is unavailable right now. Please try again in a moment.',
  generic: 'Your message could not be sent. Check your connection and try again.'
} as const;

/** Escapes HTML, then turns the model's **bold** markdown into <strong>; nothing else is rendered as markup. */
export function formatAssistantText(text: string): string {
  const escaped = text
    .replace(/&/g, '&amp;')
    .replace(/</g, '&lt;')
    .replace(/>/g, '&gt;')
    .replace(/"/g, '&quot;')
    .replace(/'/g, '&#39;');
  return escaped.replace(/\*\*(.+?)\*\*/g, '<strong>$1</strong>');
}

@Component({
  selector: 'app-tutor-chat',
  standalone: true,
  imports: [FormsModule, SuggestedTutorCardComponent, SuggestedTutorsModalComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './tutor-chat.component.html',
  styleUrl: './tutor-chat.component.css',
  host: { '[class.compact]': 'compact()' }
})
export class TutorChatComponent {
  private readonly chatService = inject(TutorChatService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly messageLog = viewChild<ElementRef<HTMLElement>>('messageLog');

  /** Panel layout: no page heading, fills its container, and lists the recommended tutors inline instead of in a modal. */
  readonly compact = input(false);

  readonly maxMessageLength = MAX_CHAT_MESSAGE_LENGTH;
  readonly formatAssistantText = formatAssistantText;

  private readonly userId = inject(AuthService).currentUser()?.id ?? null;

  readonly entries = signal<ChatEntry[]>(this.loadEntries());
  readonly draft = signal('');
  readonly sending = signal(false);
  readonly error = signal<string | null>(null);
  readonly suggestionsOpen = signal(false);

  /** Every tutor suggested in this conversation, most recent first, each once. */
  readonly allSuggestions = computed(() => {
    const seen = new Map<string, SuggestedTutorDto>();
    for (const entry of [...this.entries()].reverse()) {
      for (const tutor of entry.tutors) {
        if (!seen.has(tutor.tutorId)) {
          seen.set(tutor.tutorId, tutor);
        }
      }
    }
    return [...seen.values()];
  });

  /** One more user message plus its reply must still fit in the API's limit. */
  readonly conversationFull = computed(() => this.entries().length + 2 > MAX_CHAT_MESSAGES);
  readonly canSend = computed(
    () => !this.sending() && !this.conversationFull() && this.draft().trim().length > 0
  );

  constructor() {
    effect(() => this.saveEntries(this.entries()));

    // Keep the newest message (or the typing indicator) in view.
    afterRenderEffect(() => {
      this.entries();
      this.sending();
      const log = this.messageLog()?.nativeElement;
      if (log) {
        log.scrollTop = log.scrollHeight;
      }
    });
  }

  send(text: string = this.draft()): void {
    const content = text.trim();
    if (!content || this.sending() || this.conversationFull()) {
      return;
    }

    this.entries.update((entries) => [...entries, { role: 'user', content, tutors: [] }]);
    this.draft.set('');
    this.error.set(null);
    this.sending.set(true);

    const history: ChatMessageDto[] = this.entries().map(({ role, content }) => ({ role, content }));
    this.chatService
      .send(history)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (response) => {
          this.entries.update((entries) => [
            ...entries,
            { role: 'assistant', content: response.reply, tutors: response.suggestedTutors }
          ]);
          this.sending.set(false);
        },
        error: (error: unknown) => {
          // Take the unanswered message back so the history stays valid and the student can resend it.
          this.entries.update((entries) => entries.slice(0, -1));
          this.draft.set(content);
          this.error.set(this.describe(error));
          this.sending.set(false);
        }
      });
  }

  onKeydown(event: KeyboardEvent): void {
    if (event.key === 'Enter' && !event.shiftKey) {
      event.preventDefault();
      this.send();
    }
  }

  /** Escape on the inline tutor list goes back to the conversation instead of closing the whole panel. */
  closeInlineSuggestions(event: Event): void {
    event.preventDefault();
    event.stopPropagation();
    this.suggestionsOpen.set(false);
  }

  reset(): void {
    this.entries.set([]);
    this.suggestionsOpen.set(false);
    this.draft.set('');
    this.error.set(null);
  }

  private loadEntries(): ChatEntry[] {
    if (!this.userId) {
      return [];
    }
    try {
      const stored: unknown = JSON.parse(localStorage.getItem(chatStorageKey(this.userId)) ?? '[]');
      return Array.isArray(stored) ? (stored as ChatEntry[]) : [];
    } catch {
      return [];
    }
  }

  private saveEntries(entries: ChatEntry[]): void {
    if (!this.userId) {
      return;
    }
    try {
      if (entries.length) {
        localStorage.setItem(chatStorageKey(this.userId), JSON.stringify(entries));
      } else {
        localStorage.removeItem(chatStorageKey(this.userId));
      }
    } catch {
      // Storage full or blocked: the chat still works, it just won't survive a reload.
    }
  }

  private describe(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      if (error.status === 429) {
        return CHAT_ERROR_MESSAGES.rateLimited;
      }
      // The API words its errors in Romanian; the page around the chat is in English.
      if (error.status === 503) {
        return CHAT_ERROR_MESSAGES.unavailable;
      }
    }
    return CHAT_ERROR_MESSAGES.generic;
  }
}
