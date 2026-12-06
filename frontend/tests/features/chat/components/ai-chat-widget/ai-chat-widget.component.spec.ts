import { ComponentFixture, TestBed } from '@angular/core/testing';
import { signal } from '@angular/core';
import { Router, provideRouter } from '@angular/router';
import { By } from '@angular/platform-browser';
import { of } from 'rxjs';
import { TutorChatComponent } from '../../../../../src/app/features/chat/components/tutor-chat/tutor-chat.component';
import { AiChatWidgetComponent } from '../../../../../src/app/features/chat/components/ai-chat-widget/ai-chat-widget.component';
import { AuthService } from '../../../../../src/app/core/services/auth.service';
import { TutorChatService } from '../../../../../src/app/core/services/tutor-chat.service';

describe('AiChatWidgetComponent', () => {
  let fixture: ComponentFixture<AiChatWidgetComponent>;
  let router: Router;

  const create = (authenticated: boolean): void => {
    localStorage.clear();
    TestBed.configureTestingModule({
      imports: [AiChatWidgetComponent],
      providers: [
        provideRouter([]),
        {
          provide: AuthService,
          useValue: {
            isAuthenticated: () => authenticated,
            currentUser: signal(authenticated ? { id: 'student-1' } : null)
          }
        },
        {
          provide: TutorChatService,
          useValue: {
            send: () =>
              of({
                reply: 'Îți recomand pe Ana Pop.',
                suggestedTutors: [{ tutorId: 't-1', name: 'Ana Pop', hourlyRate: 80, subjects: ['Algoritmi'] }]
              })
          }
        }
      ]
    });
    router = TestBed.inject(Router);
    vi.spyOn(router, 'navigate').mockResolvedValue(true);
    fixture = TestBed.createComponent(AiChatWidgetComponent);
    fixture.detectChanges();
  };

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const fab = (): HTMLButtonElement => element().querySelector<HTMLButtonElement>('button.ai-chat-fab')!;
  const panel = (): HTMLElement | null => element().querySelector('[role="dialog"]');

  it('Given_ClosedWidget_When_Rendered_Then_ShowsButtonWithTooltipAndNoPanel', () => {
    create(true);

    expect(fab().getAttribute('aria-label')).toBe('Chat with an AI Agent');
    expect(fab().getAttribute('aria-expanded')).toBe('false');
    expect(fab().querySelector('.ai-chat-fab-tooltip')?.textContent).toBe('Chat with an AI Agent');
    expect(panel()).toBeNull();
  });

  it('Given_LoggedOutUser_When_ButtonPressed_Then_GoesToLoginAndKeepsPanelClosed', () => {
    create(false);

    fab().click();
    fixture.detectChanges();

    expect(router.navigate).toHaveBeenCalledWith(['/login'], { queryParams: { returnUrl: '/' } });
    expect(panel()).toBeNull();
  });

  it('Given_LoggedInUser_When_ButtonPressed_Then_OpensCompactChatAndButtonClosesIt', () => {
    create(true);

    fab().click();
    fixture.detectChanges();

    expect(panel()).not.toBeNull();
    expect(panel()!.querySelector('app-tutor-chat')!.classList).toContain('compact');
    expect(panel()!.querySelector('h1')).toBeNull();
    expect(fab().getAttribute('aria-expanded')).toBe('true');

    fab().click();
    fixture.detectChanges();
    expect(panel()).toBeNull();
  });

  it('Given_OpenPanel_When_EscapePressed_Then_ClosesAndFocusesTheButton', () => {
    create(true);
    fab().click();
    fixture.detectChanges();

    panel()!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    fixture.detectChanges();

    expect(panel()).toBeNull();
    expect(document.activeElement).toBe(fab());
  });

  it('Given_SuggestionInPanel_When_OpeningRecommendedTutors_Then_ListsThemInlineAndEscapeReturnsToChat', () => {
    create(true);
    fab().click();
    fixture.detectChanges();
    const chat = panel()!;
    fixture.debugElement.query(By.directive(TutorChatComponent)).componentInstance.send('Algoritmi');
    fixture.detectChanges();

    const recommended = Array.from(chat.querySelectorAll<HTMLButtonElement>('.header-actions button')).find((b) =>
      b.textContent!.includes('Recommended tutors')
    )!;
    recommended.click();
    fixture.detectChanges();

    expect(element().querySelector('app-suggested-tutors-modal')).toBeNull();
    expect(chat.querySelector('.inline-suggestions .card-name')?.textContent).toBe('Ana Pop');
    expect(chat.querySelector('[role="log"]')).toBeNull();

    chat.querySelector('.inline-suggestions')!.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    fixture.detectChanges();

    expect(panel()).not.toBeNull();
    expect(chat.querySelector('[role="log"]')).not.toBeNull();
  });
});
