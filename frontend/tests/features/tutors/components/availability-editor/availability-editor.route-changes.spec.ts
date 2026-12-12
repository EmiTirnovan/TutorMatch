import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject, Subject } from 'rxjs';
import { AvailabilityEditorComponent } from '../../../../../src/app/features/tutors/components/availability-editor/availability-editor.component';
import { TutorService } from '../../../../../src/app/core/services/tutor.service';
import { TutorDetailsResponse } from '../../../../../src/app/core/models/tutor.models';

const tutorWithSlot = (id: string, start: string, end: string): TutorDetailsResponse => ({
  id,
  name: `Tutor ${id}`,
  email: `${id}@test.ro`,
  bio: 'Bio',
  hourlyRate: 75,
  availability: [{ start, end }]
});

describe('AvailabilityEditorComponent route changes and teardown', () => {
  let params: BehaviorSubject<ReturnType<typeof convertToParamMap>>;
  let tutorA: Subject<TutorDetailsResponse>;
  let tutorB: Subject<TutorDetailsResponse>;

  function createComponent() {
    params = new BehaviorSubject(convertToParamMap({ id: 'A' }));
    tutorA = new Subject();
    tutorB = new Subject();

    TestBed.configureTestingModule({
      imports: [AvailabilityEditorComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ActivatedRoute, useValue: { paramMap: params.asObservable() } }
      ]
    });

    vi.spyOn(TestBed.inject(TutorService), 'getTutorById').mockImplementation((id) =>
      id === 'A' ? tutorA : tutorB
    );

    const fixture = TestBed.createComponent(AvailabilityEditorComponent);
    fixture.componentInstance.userContext.setRole('tutor');
    fixture.detectChanges();
    return fixture;
  }

  it('Given_SlowAvailabilityOfA_When_RouteChangesToB_Then_StaleResponseOfAIsIgnored', () => {
    const fixture = createComponent();
    const component = fixture.componentInstance;
    expect(tutorA.observed).toBe(true);

    params.next(convertToParamMap({ id: 'B' }));
    expect(tutorA.observed).toBe(false);

    tutorB.next(tutorWithSlot('B', '2026-11-05T10:00:00Z', '2026-11-05T11:00:00Z'));
    tutorA.next(tutorWithSlot('A', '2026-11-04T08:00:00Z', '2026-11-04T09:00:00Z')); // late, ignored

    expect(component.tutorId).toBe('B');
    expect(component.slots()).toEqual([
      { start: '2026-11-05T10:00:00.000Z', end: '2026-11-05T11:00:00.000Z' }
    ]);
    expect(component.isLoading()).toBe(false);
  });

  it('Given_PendingAvailabilityRequestAndRouteSubscription_When_ComponentDestroyed_Then_AllAreReleased', () => {
    const fixture = createComponent();
    expect(params.observed).toBe(true);
    expect(tutorA.observed).toBe(true);

    fixture.destroy();

    expect(params.observed).toBe(false);
    expect(tutorA.observed).toBe(false);
  });

  it('Given_PendingSave_When_ComponentDestroyed_Then_CancelsTheRequest', () => {
    const fixture = createComponent();
    const component = fixture.componentInstance;
    tutorA.next(tutorWithSlot('A', '2026-11-04T08:00:00Z', '2026-11-04T09:00:00Z'));
    const pendingSave = new Subject<void>();
    vi.spyOn(TestBed.inject(TutorService), 'updateAvailability').mockReturnValue(pendingSave);

    component.saveAvailability();
    expect(pendingSave.observed).toBe(true);
    fixture.destroy();

    expect(pendingSave.observed).toBe(false);
  });
});
