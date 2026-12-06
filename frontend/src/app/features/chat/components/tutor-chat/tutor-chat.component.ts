import {
  ChangeDetectionStrategy,
  Component,
  DestroyRef,
  ElementRef,
  afterRenderEffect,
  computed,
  inject,
  signal,
  viewChild
} from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { HttpErrorResponse } from '@angular/common/http';
import { FormsModule } from '@angular/forms';
import { TutorChatService } from '../../../../core/services/tutor-chat.service';
import {
  ChatMessageDto,
  ChatRole,
  MAX_CHAT_MESSAGES,
  MAX_CHAT_MESSAGE_LENGTH,
  SuggestedTutorDto
} from '../../../../core/models/tutor-chat.models';
import { PromptChipsComponent } from '../../../tutors/components/prompt-chips/prompt-chips.component';
import { SuggestedTutorCardComponent } from '../suggested-tutor-card/suggested-tutor-card.component';
import { SuggestedTutorsModalComponent } from '../suggested-tutors-modal/suggested-tutors-modal.component';

interface ChatEntry {
  role: ChatRole;
  content: string;
  tutors: SuggestedTutorDto[];
}

export const CHAT_STARTER_PROMPTS: readonly string[] = [
  'Am examen la Algoritmi în anul 1',
  'Nu înțeleg derivatele, sunt în clasa a 11-a',
  'Mă pregătesc pentru bacalaureat la română',
  'Caut ajutor la baze de date SQL'
];

export const CHAT_ERROR_MESSAGES = {
  rateLimited: 'Ai trimis prea multe mesaje într-un minut. Așteaptă puțin și încearcă din nou.',
  generic: 'Nu am putut trimite mesajul. Verifică conexiunea și încearcă din nou.'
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
  imports: [FormsModule, PromptChipsComponent, SuggestedTutorCardComponent, SuggestedTutorsModalComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './tutor-chat.component.html',
  styleUrl: './tutor-chat.component.css'
})
export class TutorChatComponent {
  private readonly chatService = inject(TutorChatService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly messageLog = viewChild<ElementRef<HTMLElement>>('messageLog');

  readonly starterPrompts = CHAT_STARTER_PROMPTS;
  readonly maxMessageLength = MAX_CHAT_MESSAGE_LENGTH;
  readonly formatAssistantText = formatAssistantText;

  readonly entries = signal<ChatEntry[]>([]);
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

  reset(): void {
    this.entries.set([]);
    this.suggestionsOpen.set(false);
    this.draft.set('');
    this.error.set(null);
  }

  private describe(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
      if (error.status === 429) {
        return CHAT_ERROR_MESSAGES.rateLimited;
      }
      const description = (error.error as { description?: unknown } | null)?.description;
      if (typeof description === 'string' && description) {
        return description;
      }
    }
    return CHAT_ERROR_MESSAGES.generic;
  }
}
