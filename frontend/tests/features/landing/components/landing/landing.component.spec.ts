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

  it('Given_Landing_When_Rendered_Then_ShowsSingleMainHeadingBadgeAndHeroImage', () => {
    const headings = element().querySelectorAll('h1');
    const heroImage = byTestId('landing-hero-image') as HTMLImageElement | null;

    expect(headings.length).toBe(1);
    expect(headings[0].textContent).toContain('Learn from peers who aced the course.');
    expect(element().querySelector('.hero-badge')?.textContent).toContain(
      'Verified University Peer Tutoring',
    );
    expect(heroImage).not.toBeNull();
    expect(heroImage?.getAttribute('src')).toBe('/images/landing-hero.jpg');
    expect(heroImage?.getAttribute('alt')?.trim().length).toBeGreaterThan(0);
  });

  it('Given_Landing_When_Rendered_Then_ShowsAllStitchSections', () => {
    expect(byTestId('landing-search')).not.toBeNull();
    expect(byTestId('landing-features')).not.toBeNull();
    expect(byTestId('landing-semantic')).not.toBeNull();
    expect(byTestId('landing-verified')).not.toBeNull();
    expect(byTestId('landing-protection')).not.toBeNull();
    expect(byTestId('landing-footer')).not.toBeNull();
  });

  it('Given_Landing_When_Rendered_Then_EverySectionIsLabelledByItsHeading', () => {
    const sections = Array.from(element().querySelectorAll('section[aria-labelledby]'));

    expect(sections.length).toBe(2);
    sections.forEach((section) => {
      const heading = element().querySelector(`#${section.getAttribute('aria-labelledby')}`);
      expect(heading?.textContent?.trim().length).toBeGreaterThan(0);
    });
  });

  it('Given_FeaturesBento_When_Rendered_Then_ListsThreeCoreValueCards', () => {
    const titles = Array.from(byTestId('landing-features')!.querySelectorAll('.bento-title')).map(
      (el) => el.textContent?.trim(),
    );

    expect(titles).toEqual([
      'Natural-language search',
      'Verified peers, real results',
      'Escrow & 12h free cancellation',
    ]);
  });

  it('Given_ProtectionCard_When_Rendered_Then_StatesTwelveHourFreeCancellation', () => {
    expect(byTestId('landing-protection')?.textContent).toContain(
      'Cancel for free up to 12 hours',
    );
  });

  it('Given_SemanticCard_When_Rendered_Then_MentionsKeywordFallbackAndClickableExample', () => {
    const card = byTestId('landing-semantic')!;
    const text = card.textContent ?? '';

    expect(text).toContain('up to');
    expect(text).toContain('keyword search');

    const exampleBtn = card.querySelector<HTMLButtonElement>('.search-preview-pill');
    exampleBtn?.click();
    expect(navigateSpy).toHaveBeenCalledWith(['/tutors/search'], {
      queryParams: { q: 'Pointers in C, AVL trees, SQL' },
    });
  });

  it('Given_Landing_When_Rendered_Then_CallsToActionLinkToTheRightRoutes', () => {
    expect(hrefOf('landing-login-btn')).toBe('/login');
    expect(hrefOf('landing-find-tutor-btn')).toBe('/tutors/search');
    expect(hrefOf('landing-become-tutor-btn')).toBe('/register?role=tutor');
    expect(hrefOf('landing-tutors-cta')).toBe('/register?role=tutor');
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

  it('Given_HeroMouseMove_When_MovingPointer_Then_UpdatesSpotlightCoordinates', () => {
    const hero = element().querySelector('#hero') as HTMLElement;
    vi.spyOn(hero, 'getBoundingClientRect').mockReturnValue({
      left: 0,
      top: 0,
      width: 1000,
      height: 500,
      right: 1000,
      bottom: 500,
      x: 0,
      y: 0,
      toJSON: () => ({}),
    });

    hero.dispatchEvent(new MouseEvent('mousemove', { clientX: 250, clientY: 125 }));

    expect(component.spotlightX()).toBe('25.00%');
    expect(component.spotlightY()).toBe('25.00%');
  });
});
