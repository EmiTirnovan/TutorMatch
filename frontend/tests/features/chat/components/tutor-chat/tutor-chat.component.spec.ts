import { ComponentFixture, TestBed } from '@angular/core/testing';
import { HttpErrorResponse } from '@angular/common/http';
import { provideRouter } from '@angular/router';
import { Observable, Subject, of, throwError } from 'rxjs';
import {
  CHAT_ERROR_MESSAGES,
  TutorChatComponent,
  formatAssistantText
} from '../../../../../src/app/features/chat/components/tutor-chat/tutor-chat.component';
import { signal } from '@angular/core';
import { TutorChatService } from '../../../../../src/app/core/services/tutor-chat.service';
import { AuthService } from '../../../../../src/app/core/services/auth.service';
import {
  ChatMessageDto,
  MAX_CHAT_MESSAGES,
  TutorChatResponseDto
} from '../../../../../src/app/core/models/tutor-chat.models';

describe('TutorChatComponent', () => {
  let fixture: ComponentFixture<TutorChatComponent>;
  let component: TutorChatComponent;
  let sendSpy: ReturnType<typeof vi.fn<(messages: ChatMessageDto[]) => Observable<TutorChatResponseDto>>>;

  const reply = (text: string, tutors: TutorChatResponseDto['suggestedTutors'] = []): TutorChatResponseDto => ({
    reply: text,
    suggestedTutors: tutors
  });

  const storageKey = 'tutormatch_chat_student-1';

  beforeEach(() => {
    localStorage.clear();
    sendSpy = vi.fn<(messages: ChatMessageDto[]) => Observable<TutorChatResponseDto>>();
    TestBed.configureTestingModule({
      imports: [TutorChatComponent],
      providers: [
        provideRouter([]),
        { provide: TutorChatService, useValue: { send: sendSpy } },
        { provide: AuthService, useValue: { currentUser: signal({ id: 'student-1' }) } }
      ]
    });
    fixture = TestBed.createComponent(TutorChatComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const userBubbles = (): string[] =>
    Array.from(element().querySelectorAll('.message-user .bubble')).map((b) => b.textContent!.trim());
  const assistantBubbles = (): string[] =>
    Array.from(element().querySelectorAll('.message-assistant .bubble')).map((b) => b.textContent!.trim());

  const names = (selector: string): string[] =>
    Array.from(element().querySelectorAll(`${selector} .card-name`)).map((n) => n.textContent!.trim());
  const suggestionsButton = (): HTMLButtonElement | undefined =>
    Array.from(element().querySelectorAll<HTMLButtonElement>('.header-actions button')).find((b) =>
      b.textContent!.includes('Recommended tutors')
    );

  const type = (text: string): void => {
    component.draft.set(text);
    fixture.detectChanges();
  };

  it('Given_NewPage_When_Rendered_Then_ShowsGreetingWithoutSuggestedPromptsAndSendDisabled', () => {
    expect(assistantBubbles()[0]).toContain('Cu ce materie ai nevoie de ajutor');
    expect(element().querySelector('app-prompt-chips')).toBeNull();
    expect(element().querySelector<HTMLButtonElement>('button[type="submit"]')!.disabled).toBe(true);
  });

  it('Given_Message_When_Sent_Then_PostsHistoryWithoutGreetingAndRendersReplyAndTutorCards', () => {
    sendSpy.mockReturnValue(
      of(reply('Îți recomand pe **Andrei Pavel**.', [
        { tutorId: 't-1', name: 'Andrei Pavel', hourlyRate: 120, subjects: ['Algoritmi'] }
      ]))
    );
    type('  Algoritmi, anul 1  ');

    component.send();
    fixture.detectChanges();

    expect(sendSpy).toHaveBeenCalledWith([{ role: 'user', content: 'Algoritmi, anul 1' }]);
    expect(userBubbles()).toEqual(['Algoritmi, anul 1']);
    expect(element().querySelector('.bubble strong')?.textContent).toBe('Andrei Pavel');
    const cards = element().querySelectorAll<HTMLAnchorElement>('.message-assistant .message-tutors a');
    expect(cards.length).toBe(1);
    expect(cards[0].textContent).toContain('120 RON');
    expect(cards[0].getAttribute('href')).toBe('/tutors/t-1');
    expect(component.draft()).toBe('');
  });

  it('Given_StudentAsksForAnotherTutor_When_NewSuggestionArrives_Then_ShowsItsCardInTheConversationAndListsAllInTheModal', () => {
    const ioana = { tutorId: 't-1', name: 'Ioana Marin', hourlyRate: 90, subjects: ['Matematică'] };
    const cristina = { tutorId: 't-2', name: 'Cristina Pop', hourlyRate: 70, subjects: ['Matematică'] };
    sendSpy
      .mockReturnValueOnce(of(reply('**Ioana Marin**, 90 lei.', [ioana])))
      .mockReturnValueOnce(of(reply('**Cristina Pop**, 70 lei. Sau tot Ioana Marin.', [cristina, ioana])));

    component.send('Mate, clasa a 11-a');
    fixture.detectChanges();
    expect(suggestionsButton()!.textContent).toContain('(1)');

    component.send('Vreau alt tutor');
    fixture.detectChanges();
    expect(names('.message-tutors')).toEqual(['Ioana Marin', 'Cristina Pop', 'Ioana Marin']);
    expect(suggestionsButton()!.textContent).toContain('(2)');

    suggestionsButton()!.click();
    fixture.detectChanges();
    expect(names('[role="dialog"]')).toEqual(['Cristina Pop', 'Ioana Marin']);

    element().querySelector<HTMLButtonElement>('[role="dialog"] .btn-close')!.click();
    fixture.detectChanges();
    expect(element().querySelector('[role="dialog"]')).toBeNull();

    component.reset();
    fixture.detectChanges();
    expect(suggestionsButton()).toBeUndefined();
    expect(element().querySelector('.message-tutors')).toBeNull();
  });

  it('Given_ConversationWithSuggestion_When_PageIsOpenedAgain_Then_RestoresItUntilNewChat', () => {
    const ioana = { tutorId: 't-1', name: 'Ioana Marin', hourlyRate: 90, subjects: ['Matematică'] };
    sendSpy.mockReturnValue(of(reply('**Ioana Marin**, 90 lei.', [ioana])));
    component.send('Mate, clasa a 11-a');
    fixture.detectChanges();
    fixture.destroy();

    fixture = TestBed.createComponent(TutorChatComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
    expect(userBubbles()).toEqual(['Mate, clasa a 11-a']);
    expect(names('.message-tutors')).toEqual(['Ioana Marin']);

    component.reset();
    fixture.detectChanges();
    expect(localStorage.getItem(storageKey)).toBeNull();
  });

  it('Given_CorruptStoredChat_When_PageOpens_Then_StartsEmpty', () => {
    localStorage.setItem(storageKey, '{not json');

    fixture = TestBed.createComponent(TutorChatComponent);
    fixture.detectChanges();

    expect(fixture.componentInstance.entries()).toEqual([]);
  });

  it('Given_PreviousTurns_When_SendingAgain_Then_PostsTheWholeConversation', () => {
    sendSpy.mockReturnValueOnce(of(reply('Ce nivel?'))).mockReturnValueOnce(of(reply('Gata.')));

    component.send('Mate');
    component.send('Clasa a 11-a');

    expect(sendSpy).toHaveBeenLastCalledWith([
      { role: 'user', content: 'Mate' },
      { role: 'assistant', content: 'Ce nivel?' },
      { role: 'user', content: 'Clasa a 11-a' }
    ]);
  });

  it('Given_PendingReply_When_Waiting_Then_ShowsTypingIndicatorAndBlocksSecondSend', () => {
    const pending = new Subject<TutorChatResponseDto>();
    sendSpy.mockReturnValue(pending);

    component.send('Salut');
    type('încă un mesaj');

    expect(element().querySelector('.typing')).not.toBeNull();
    expect(component.canSend()).toBe(false);
    component.send();
    expect(sendSpy).toHaveBeenCalledTimes(1);

    pending.next(reply('Bună!'));
    fixture.detectChanges();
    expect(element().querySelector('.typing')).toBeNull();
  });

  it('Given_ServiceUnavailable_When_Sending_Then_ShowsUnavailableMessageAndRestoresDraft', () => {
    sendSpy.mockReturnValue(
      throwError(() => new HttpErrorResponse({
        status: 503,
        error: { code: 'Chat.Unavailable', description: 'Asistentul nu este disponibil momentan.' }
      }))
    );

    component.send('Salut');
    fixture.detectChanges();

    expect(element().querySelector('[role="alert"]')?.textContent).toContain(CHAT_ERROR_MESSAGES.unavailable);
    expect(userBubbles()).toEqual([]);
    expect(component.draft()).toBe('Salut');
  });

  it.each([
    [new HttpErrorResponse({ status: 429 }), CHAT_ERROR_MESSAGES.rateLimited],
    [new HttpErrorResponse({ status: 0 }), CHAT_ERROR_MESSAGES.generic],
    [new Error('boom'), CHAT_ERROR_MESSAGES.generic]
  ])('Given_Failure_%#_When_Sending_Then_ShowsFriendlyMessage', (failure, expected) => {
    sendSpy.mockReturnValue(throwError(() => failure));

    component.send('Salut');

    expect(component.error()).toBe(expected);
  });

  it('Given_EnterKey_When_Pressed_Then_SendsButShiftEnterDoesNot', () => {
    sendSpy.mockReturnValue(of(reply('Ok')));
    type('Salut');
    const textarea = element().querySelector('textarea')!;

    textarea.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', shiftKey: true }));
    expect(sendSpy).not.toHaveBeenCalled();

    textarea.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    expect(sendSpy).toHaveBeenCalledTimes(1);
  });

  it('Given_ConversationAtLimit_When_Rendered_Then_DisablesInputUntilReset', () => {
    sendSpy.mockReturnValue(of(reply('Ok')));
    for (let i = 0; i < MAX_CHAT_MESSAGES / 2; i++) {
      component.send(`mesaj ${i}`);
    }
    fixture.detectChanges();

    expect(component.conversationFull()).toBe(true);
    expect(element().querySelector('[role="status"]')?.textContent).toContain('message limit');
    component.send('încă unul');
    expect(sendSpy).toHaveBeenCalledTimes(MAX_CHAT_MESSAGES / 2);

    component.reset();
    fixture.detectChanges();
    expect(component.entries()).toEqual([]);
    expect(component.conversationFull()).toBe(false);
  });
});

describe('formatAssistantText', () => {
  it('Given_BoldMarkdown_When_Formatting_Then_RendersStrong', () => {
    expect(formatAssistantText('Alege **Ioana Marin** – 90 lei')).toBe('Alege <strong>Ioana Marin</strong> – 90 lei');
  });

  it('Given_HtmlInReply_When_Formatting_Then_EscapesIt', () => {
    expect(formatAssistantText('<img src=x onerror=alert(1)> **ok**')).toBe(
      '&lt;img src=x onerror=alert(1)&gt; <strong>ok</strong>'
    );
  });
});
