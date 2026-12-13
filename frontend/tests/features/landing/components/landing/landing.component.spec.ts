import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { DEFAULT_PROMPT_CHIPS } from '../../../../../src/app/features/tutors/components/prompt-chips/prompt-chips.component';
import { LandingComponent } from '../../../../../src/app/features/landing/components/landing/landing.component';

describe('LandingComponent', () => {
  let fixture: ComponentFixture<LandingComponent>;
  let component: LandingComponent;
  let router: Router;
  let navigateSpy: ReturnType<typeof vi.spyOn>;

  const element = (): HTMLElement => fixture.nativeElement as HTMLElement;
  const byTestId = (id: string): HTMLElement | null =>
    element().querySelector(`[data-testid="${id}"]`);
  const hrefOf = (id: string): string | null | undefined => byTestId(id)?.getAttribute('href');

  const typeAndSubmit = (text: string): void => {
    const input = element().querySelector('#semantic-search-input') as HTMLInputElement;
    input.value = text;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    (element().querySelector('app-semantic-search-bar form') as HTMLFormElement).dispatchEvent(
      new Event('submit'),
    );
    fixture.detectChanges();
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [LandingComponent],
      providers: [provideRouter([])],
    }).compileComponents();

    router = TestBed.inject(Router);
    navigateSpy = vi.spyOn(router, 'navigate').mockReturnValue(Promise.resolve(true));

    fixture = TestBed.createComponent(LandingComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('Given_Landing_When_Rendered_Then_ShowsSingleMainHeadingAndBadge', () => {
    const headings = element().querySelectorAll('h1');

    expect(headings.length).toBe(1);
    expect(headings[0].textContent).toContain("Find a tutor for the problem you're stuck on");
    expect(element().querySelector('.hero .badge')?.textContent).toContain(
      'University peer tutoring',
    );
  });

  it('Given_Landing_When_Rendered_Then_ShowsAllSections', () => {
    expect(byTestId('landing-search')).not.toBeNull();
    expect(byTestId('landing-preview')).not.toBeNull();
    expect(byTestId('landing-how-it-works')).not.toBeNull();
    expect(byTestId('landing-semantic')).not.toBeNull();
    expect(byTestId('landing-for-tutors')).not.toBeNull();
    expect(byTestId('landing-final-cta')).not.toBeNull();
    expect(byTestId('landing-footer')).not.toBeNull();
  });

  it('Given_Landing_When_Rendered_Then_EverySectionIsLabelledByItsHeading', () => {
    const sections = Array.from(element().querySelectorAll('section[aria-labelledby]'));

    expect(sections.length).toBe(5);
    sections.forEach((section) => {
      const heading = element().querySelector(`#${section.getAttribute('aria-labelledby')}`);
      expect(heading?.textContent?.trim().length).toBeGreaterThan(0);
    });
  });

  it('Given_HowItWorks_When_Rendered_Then_ListsThreeOrderedSteps', () => {
    const steps = Array.from(byTestId('landing-how-it-works')!.querySelectorAll('ol > li'));

    expect(steps.map((step) => step.querySelector('h3')?.textContent?.trim())).toEqual([
      'Describe the problem',
      'Compare tutors',
      'Book a time slot',
    ]);
  });

  it('Given_HowItWorks_When_Rendered_Then_StatesTheTwelveHourCancellationRule', () => {
    expect(byTestId('landing-how-it-works')?.textContent).toContain(
      'Cancel for free up to 12 hours',
    );
  });

  it('Given_Preview_When_Rendered_Then_IsLabelledAsSampleData', () => {
    const preview = byTestId('landing-preview')!;

    expect(preview.querySelector('figcaption')?.textContent).toContain('sample data');
    expect(preview.querySelectorAll('.preview-subjects .badge').length).toBe(3);
  });

  it('Given_SemanticSection_When_Rendered_Then_MentionsKeywordFallbackAndMakesNoAccuracyPromise', () => {
    const text = byTestId('landing-semantic')!.textContent ?? '';

    expect(text).toContain('up to five tutors');
    expect(text).toContain('keyword search');
    expect(text).not.toMatch(/\d+\s?%/);
    expect(text).not.toMatch(/guarantee/i);
  });

  it('Given_Landing_When_Rendered_Then_CallsToActionLinkToTheRightRoutes', () => {
    expect(hrefOf('landing-find-tutor-btn')).toBe('/tutors/search');
    expect(hrefOf('landing-become-tutor-btn')).toBe('/register?role=tutor');
    expect(hrefOf('landing-tutors-cta')).toBe('/register?role=tutor');
    expect(hrefOf('landing-final-search-btn')).toBe('/tutors/search');
    expect(hrefOf('landing-final-login-btn')).toBe('/login');
  });

  it('Given_Footer_When_Rendered_Then_ShowsNavigationLinks', () => {
    const links = Array.from(byTestId('landing-footer')!.querySelectorAll('nav a'));

    expect(links.map((link) => [link.textContent?.trim(), link.getAttribute('href')])).toEqual([
      ['Discover tutors', '/tutors/search'],
      ['Become a tutor', '/register?role=tutor'],
      ['Log in', '/login'],
    ]);
    expect(byTestId('landing-footer')?.querySelector('nav')?.getAttribute('aria-label')).toBe(
      'Footer',
    );
  });

  it('Given_HeroSearch_When_Rendered_Then_ShowsSearchBarAndDefaultPromptChips', () => {
    const chips = Array.from(element().querySelectorAll('app-prompt-chips .chip'));

    expect(element().querySelector('#semantic-search-input')).not.toBeNull();
    expect(chips.map((chip) => chip.textContent?.trim())).toEqual([...DEFAULT_PROMPT_CHIPS]);
  });

  it('Given_TypedQuery_When_Submitting_Then_NavigatesToSearchWithTrimmedQueryParam', () => {
    typeAndSubmit('  pointeri in C  ');

    expect(navigateSpy).toHaveBeenCalledWith(['/tutors/search'], {
      queryParams: { q: 'pointeri in C' },
    });
  });

  it('Given_EmptyQuery_When_Submitting_Then_DoesNotNavigate', () => {
    typeAndSubmit('   ');

    expect(navigateSpy).not.toHaveBeenCalled();
  });

  it('Given_PromptChip_When_Clicked_Then_NavigatesToSearchWithThatPrompt', () => {
    const chip = element().querySelectorAll<HTMLButtonElement>('app-prompt-chips .chip')[1];

    chip.click();

    expect(navigateSpy).toHaveBeenCalledWith(['/tutors/search'], {
      queryParams: { q: 'Algoritmi de sortare' },
    });
    expect(component.query()).toBe('Algoritmi de sortare');
  });

  it('Given_BlankText_When_CallingOnSearch_Then_IgnoresIt', () => {
    component.onSearch('   ');

    expect(navigateSpy).not.toHaveBeenCalled();
  });
});
