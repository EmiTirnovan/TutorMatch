import { ComponentFixture, TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { SubjectAutocompleteComponent } from '../../../../../src/app/features/tutors/components/subject-autocomplete/subject-autocomplete.component';
import { SubjectService } from '../../../../../src/app/core/services/subject.service';

describe('SubjectAutocompleteComponent', () => {
  let component: SubjectAutocompleteComponent;
  let fixture: ComponentFixture<SubjectAutocompleteComponent>;
  let subjectService: SubjectService;

  beforeEach(async () => {
    vi.useFakeTimers();
    const subjectServiceMock = {
      suggestSubjects: vi.fn().mockReturnValue(of(['Algoritmi', 'Arhitectura', 'Algebra']))
    };

    await TestBed.configureTestingModule({
      imports: [SubjectAutocompleteComponent],
      providers: [
        { provide: SubjectService, useValue: subjectServiceMock }
      ]
    }).compileComponents();

    fixture = TestBed.createComponent(SubjectAutocompleteComponent);
    component = fixture.componentInstance;
    subjectService = TestBed.inject(SubjectService);
    fixture.detectChanges();
  });

  afterEach(() => {
    vi.useRealTimers();
  });

  it('Given_Component_When_Initialized_Then_HasComboboxRoleAndCollapsedState', () => {
    const input = fixture.nativeElement.querySelector('input') as HTMLInputElement;

    expect(input.getAttribute('role')).toBe('combobox');
    expect(input.getAttribute('aria-autocomplete')).toBe('list');
    expect(input.getAttribute('aria-expanded')).toBe('false');
    expect(component.isOpen()).toBe(false);
  });

  it('Given_UserTypesQuery_When_Debounced_Then_CallsServiceAndDisplaysSuggestions', () => {
    component.queryControl.setValue('alg');
    vi.advanceTimersByTime(199); // Before 200ms debounce
    expect(subjectService.suggestSubjects).not.toHaveBeenCalled();

    vi.advanceTimersByTime(1); // 200ms reached
    fixture.detectChanges();

    expect(subjectService.suggestSubjects).toHaveBeenCalledWith('alg');
    expect(component.suggestions()).toEqual(['Algoritmi', 'Arhitectura', 'Algebra']);
    expect(component.isOpen()).toBe(true);

    const input = fixture.nativeElement.querySelector('input') as HTMLInputElement;
    expect(input.getAttribute('aria-expanded')).toBe('true');

    const options = fixture.nativeElement.querySelectorAll('li[role="option"]');
    expect(options.length).toBe(3);
  });

  it('Given_DistinctUntilChanged_When_TypingSameValue_Then_DoesNotRequery', () => {
    component.queryControl.setValue('algo');
    vi.advanceTimersByTime(200);
    expect(subjectService.suggestSubjects).toHaveBeenCalledTimes(1);

    component.queryControl.setValue('algo');
    vi.advanceTimersByTime(200);
    expect(subjectService.suggestSubjects).toHaveBeenCalledTimes(1);
  });

  it('Given_ServiceReturnsMoreThanThree_When_Displaying_Then_LimitsToMaxThree', () => {
    vi.spyOn(subjectService, 'suggestSubjects').mockReturnValue(
      of(['Subj1', 'Subj2', 'Subj3', 'Subj4', 'Subj5'])
    );

    component.queryControl.setValue('test');
    vi.advanceTimersByTime(200);
    fixture.detectChanges();

    expect(component.suggestions().length).toBe(3);
    expect(component.suggestions()).toEqual(['Subj1', 'Subj2', 'Subj3']);
  });

  it('Given_SuggestionsOpen_When_NavigatingWithArrows_Then_UpdatesActiveIndexAndAriaDescendant', () => {
    component.queryControl.setValue('alg');
    vi.advanceTimersByTime(200);
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector('input') as HTMLInputElement;

    // Arrow Down -> Index 0
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown' }));
    fixture.detectChanges();
    expect(component.activeIndex()).toBe(0);
    expect(input.getAttribute('aria-activedescendant')).toBe('subject-autocomplete-input-option-0');

    // Arrow Down -> Index 1
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown' }));
    fixture.detectChanges();
    expect(component.activeIndex()).toBe(1);

    // Arrow Up -> Index 0
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowUp' }));
    fixture.detectChanges();
    expect(component.activeIndex()).toBe(0);
  });

  it('Given_ActiveOption_When_PressingEnter_Then_EmitsSelectionAndCloses', () => {
    let selected: string | undefined;
    component.subjectSelected.subscribe(val => selected = val);

    component.queryControl.setValue('alg');
    vi.advanceTimersByTime(200);
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector('input') as HTMLInputElement;
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'ArrowDown' })); // activeIndex = 0 ("Algoritmi")
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));
    fixture.detectChanges();

    expect(selected).toBe('Algoritmi');
    expect(component.isOpen()).toBe(false);
  });

  it('Given_SuggestionsOpen_When_ClickingOption_Then_EmitsSelection', () => {
    let selected: string | undefined;
    component.subjectSelected.subscribe(val => selected = val);

    component.queryControl.setValue('alg');
    vi.advanceTimersByTime(200);
    fixture.detectChanges();

    const options = fixture.nativeElement.querySelectorAll('li[role="option"]') as NodeListOf<HTMLElement>;
    options[1].dispatchEvent(new MouseEvent('mousedown'));
    fixture.detectChanges();

    expect(selected).toBe('Arhitectura');
    expect(component.isOpen()).toBe(false);
  });

  it('Given_SuggestionsOpen_When_PressingEscape_Then_ClosesDropdown', () => {
    component.queryControl.setValue('alg');
    vi.advanceTimersByTime(200);
    fixture.detectChanges();

    expect(component.isOpen()).toBe(true);

    const input = fixture.nativeElement.querySelector('input') as HTMLInputElement;
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape' }));
    fixture.detectChanges();

    expect(component.isOpen()).toBe(false);
    expect(input.getAttribute('aria-expanded')).toBe('false');
  });

  it('Given_CustomSubject_When_PressingEnterWithoutActiveSelection_Then_EmitsCustomSubject', () => {
    let selected: string | undefined;
    component.subjectSelected.subscribe(val => selected = val);

    component.queryControl.setValue('Quantum Computing');
    vi.advanceTimersByTime(200);
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector('input') as HTMLInputElement;
    input.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter' }));

    expect(selected).toBe('Quantum Computing');
  });

  it('Given_DuplicateSubject_When_Selected_Then_DoesNotEmitDuplicate', () => {
    fixture.componentRef.setInput('selectedSubjects', ['Algoritmi', 'Java']);
    fixture.detectChanges();

    let emitted = false;
    component.subjectSelected.subscribe(() => emitted = true);

    component.selectSubject('algoritmi'); // Same subject, different casing

    expect(emitted).toBe(false);
  });

  it('Given_ServiceError_When_Fetching_Then_SetsHasErrorAndLeavesDropdownOpenForCustomEntry', () => {
    vi.spyOn(subjectService, 'suggestSubjects').mockReturnValue(throwError(() => new Error('Network error')));

    component.queryControl.setValue('error test');
    vi.advanceTimersByTime(200);
    fixture.detectChanges();

    expect(component.hasError()).toBe(true);
    expect(component.isLoading()).toBe(false);

    const errorNotice = fixture.nativeElement.querySelector('.error-notice');
    expect(errorNotice).toBeTruthy();
  });

  describe('keyboard behavior', () => {
    function openWithSuggestions(): void {
      component.queryControl.setValue('alg');
      vi.advanceTimersByTime(200);
      fixture.detectChanges();
    }

    function press(key: string): KeyboardEvent {
      const input = fixture.nativeElement.querySelector('input') as HTMLInputElement;
      const event = new KeyboardEvent('keydown', { key, cancelable: true });
      input.dispatchEvent(event);
      fixture.detectChanges();
      return event;
    }

    it('Given_NoActiveOption_When_PressingArrowUp_Then_SelectsLastSuggestion', () => {
      openWithSuggestions();

      const event = press('ArrowUp');

      expect(component.activeIndex()).toBe(2);
      expect(event.defaultPrevented).toBe(true);
    });

    it('Given_LastOptionActive_When_PressingArrowDown_Then_WrapsToFirst', () => {
      openWithSuggestions();
      press('ArrowUp'); // last (index 2)

      press('ArrowDown');

      expect(component.activeIndex()).toBe(0);
    });

    it('Given_FirstOptionActive_When_PressingArrowUp_Then_WrapsToLast', () => {
      openWithSuggestions();
      press('ArrowDown'); // first (index 0)

      press('ArrowUp');

      expect(component.activeIndex()).toBe(2);
    });

    it('Given_ClosedListWithSuggestions_When_PressingArrowDown_Then_ReopensAndActivatesFirst', () => {
      openWithSuggestions();
      press('Escape');
      expect(component.isOpen()).toBe(false);

      press('ArrowDown');

      expect(component.isOpen()).toBe(true);
      expect(component.activeIndex()).toBe(0);
    });

    it('Given_ClosedListWithSuggestions_When_PressingArrowUp_Then_DoesNotReopenList', () => {
      openWithSuggestions();
      press('Escape');

      press('ArrowUp');

      expect(component.isOpen()).toBe(false);
    });

    it('Given_NoSuggestions_When_PressingArrows_Then_KeepsStateButPreventsDefault', () => {
      const down = press('ArrowDown');
      const up = press('ArrowUp');

      expect(component.activeIndex()).toBe(-1);
      expect(component.isOpen()).toBe(false);
      expect(down.defaultPrevented).toBe(true);
      expect(up.defaultPrevented).toBe(true);
    });

    it('Given_ActiveOption_When_PressingEnter_Then_PreventsDefaultSoParentFormIsNotSubmitted', () => {
      openWithSuggestions();
      press('ArrowDown');

      const event = press('Enter');

      expect(event.defaultPrevented).toBe(true);
    });

    it('Given_CustomNotAllowedAndNoActiveOption_When_PressingEnter_Then_EmitsNothingButPreventsDefault', () => {
      fixture.componentRef.setInput('allowCustom', false);
      const emitted: string[] = [];
      component.subjectSelected.subscribe((v) => emitted.push(v));
      component.queryControl.setValue('Quantum Computing');
      vi.advanceTimersByTime(200);
      fixture.detectChanges();

      const event = press('Enter');

      expect(emitted).toEqual([]);
      expect(event.defaultPrevented).toBe(true);
    });

    it('Given_EmptyQuery_When_PressingEnter_Then_EmitsNothing', () => {
      const emitted: string[] = [];
      component.subjectSelected.subscribe((v) => emitted.push(v));

      const event = press('Enter');

      expect(emitted).toEqual([]);
      expect(event.defaultPrevented).toBe(true);
    });

    it('Given_OpenList_When_PressingEscape_Then_PreventsDefaultAndResetsActiveOption', () => {
      openWithSuggestions();
      press('ArrowDown');

      const event = press('Escape');

      expect(event.defaultPrevented).toBe(true);
      expect(component.isOpen()).toBe(false);
      expect(component.activeIndex()).toBe(-1);
    });

    it('Given_DisabledInput_When_PressingKeys_Then_IgnoresThemAndDoesNotPreventDefault', () => {
      openWithSuggestions();
      fixture.componentRef.setInput('disabled', true);
      fixture.detectChanges();

      const event = new KeyboardEvent('keydown', { key: 'ArrowDown', cancelable: true });
      component.onKeyDown(event);

      expect(component.activeIndex()).toBe(-1);
      expect(event.defaultPrevented).toBe(false);
    });

    it('Given_DisabledFormControl_When_PressingEnter_Then_IgnoresKeyAndEmitsNothing', () => {
      const emitted: string[] = [];
      component.subjectSelected.subscribe((v) => emitted.push(v));
      component.queryControl.setValue('Quantum Computing');
      component.setDisabledState(true);

      const event = new KeyboardEvent('keydown', { key: 'Enter', cancelable: true });
      component.onKeyDown(event);

      expect(emitted).toEqual([]);
      expect(event.defaultPrevented).toBe(false);
    });

    it('Given_OpenList_When_PressingUnhandledKey_Then_LeavesStateAndDefaultUntouched', () => {
      openWithSuggestions();
      press('ArrowDown');

      const event = press('a');

      expect(component.activeIndex()).toBe(0);
      expect(component.isOpen()).toBe(true);
      expect(event.defaultPrevented).toBe(false);
    });

    it('Given_OpenList_When_PressingTab_Then_ClosesListWithoutSelectingOrBlockingFocus', () => {
      const emitted: string[] = [];
      component.subjectSelected.subscribe((v) => emitted.push(v));
      openWithSuggestions();
      press('ArrowDown'); // highlights "Algoritmi" but it must not be picked

      const event = press('Tab');

      expect(component.isOpen()).toBe(false);
      expect(component.activeIndex()).toBe(-1);
      expect(component.queryControl.value).toBe('alg');
      expect(emitted).toEqual([]);
      expect(event.defaultPrevented).toBe(false);
    });

    it('Given_ClosedListAndNoSuggestions_When_PressingTab_Then_DoesNothingAndKeepsDefault', () => {
      const event = press('Tab');

      expect(component.isOpen()).toBe(false);
      expect(event.defaultPrevented).toBe(false);
    });

    it('Given_ActiveOption_When_TextChanges_Then_ClearsHighlightButKeepsSuggestions', () => {
      openWithSuggestions();
      press('ArrowDown');
      const input = fixture.nativeElement.querySelector('input') as HTMLInputElement;
      expect(input.getAttribute('aria-activedescendant')).toBe('subject-autocomplete-input-option-0');

      input.value = 'alge';
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();

      expect(component.activeIndex()).toBe(-1);
      expect(input.hasAttribute('aria-activedescendant')).toBe(false);
      expect(component.suggestions()).toEqual(['Algoritmi', 'Arhitectura', 'Algebra']);
      expect(component.isOpen()).toBe(true);
    });

    it('Given_StaleHighlight_When_TextChangesAndEnterIsPressed_Then_UsesTypedTextNotOldSuggestion', () => {
      let selected: string | undefined;
      component.subjectSelected.subscribe((v) => (selected = v));
      openWithSuggestions();
      press('ArrowDown'); // "Algoritmi" highlighted for the old text

      const input = fixture.nativeElement.querySelector('input') as HTMLInputElement;
      input.value = 'alge';
      input.dispatchEvent(new Event('input'));
      press('Enter'); // new suggestions have not arrived yet

      expect(selected).toBe('alge');
    });
  });
});
