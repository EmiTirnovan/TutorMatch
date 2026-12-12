import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';
import { BehaviorSubject, Subject, of } from 'rxjs';
import { TutorProfileComponent } from '../../../../../src/app/features/tutors/components/tutor-profile/tutor-profile.component';
import { TutorService } from '../../../../../src/app/core/services/tutor.service';
import { SessionService } from '../../../../../src/app/core/services/session.service';
import { TutorDetailsResponse } from '../../../../../src/app/core/models/tutor.models';
import { SessionResponse } from '../../../../../src/app/core/models/session.models';

const tutor = (id: string, name: string): TutorDetailsResponse => ({
  id,
  name,
  email: `${id}@test.ro`,
  bio: `Bio of ${name}`,
  hourlyRate: 75,
  subjects: ['Algoritmi'],
  availability: []
});

describe('TutorProfileComponent route changes and teardown', () => {
  let params: BehaviorSubject<ReturnType<typeof convertToParamMap>>;
  let tutorA: Subject<TutorDetailsResponse>;
  let tutorB: Subject<TutorDetailsResponse>;
  let sessionsA: Subject<SessionResponse[]>;
  let sessionsB: Subject<SessionResponse[]>;

  function createComponent() {
    params = new BehaviorSubject(convertToParamMap({ id: 'A' }));
    tutorA = new Subject();
    tutorB = new Subject();
    sessionsA = new Subject();
    sessionsB = new Subject();

    TestBed.configureTestingModule({
      imports: [TutorProfileComponent],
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
    vi.spyOn(TestBed.inject(SessionService), 'getBookedSessionsForTutor').mockImplementation((id) =>
      id === 'A' ? sessionsA : sessionsB
    );

    const fixture = TestBed.createComponent(TutorProfileComponent);
    fixture.detectChanges();
    return fixture;
  }

  it('Given_SlowTutorA_When_RouteChangesToB_Then_StaleResponseOfAIsIgnored', () => {
    const fixture = createComponent();
    const component = fixture.componentInstance;
    expect(tutorA.observed).toBe(true);

    params.next(convertToParamMap({ id: 'B' }));
    expect(tutorA.observed).toBe(false);

    tutorB.next(tutor('B', 'Tutor B'));
    tutorA.next(tutor('A', 'Tutor A')); // arrives late, nobody listens anymore

    expect(component.tutor()?.id).toBe('B');
    expect(component.isLoading()).toBe(false);
  });

  it('Given_LoadedTutorAWithPendingSessions_When_RouteChangesToB_Then_SessionsOfAAreCancelled', () => {
    const fixture = createComponent();
    tutorA.next(tutor('A', 'Tutor A'));
    expect(sessionsA.observed).toBe(true);

    params.next(convertToParamMap({ id: 'B' }));

    expect(sessionsA.observed).toBe(false);
    tutorB.next(tutor('B', 'Tutor B'));
    expect(sessionsB.observed).toBe(true);
    expect(fixture.componentInstance.tutor()?.id).toBe('B');
  });

  it('Given_BookedSessionsReload_When_PreviousReloadIsStillPending_Then_OnlyLatestIsKept', () => {
    const fixture = createComponent();
    tutorA.next(tutor('A', 'Tutor A'));
    const firstReload = sessionsA;
    expect(firstReload.observed).toBe(true);

    sessionsA = new Subject();
    fixture.componentInstance.loadBookedSessions('A');

    expect(firstReload.observed).toBe(false);
    expect(sessionsA.observed).toBe(true);
  });

  it('Given_PendingRequestsAndRouteSubscription_When_ComponentDestroyed_Then_AllAreReleased', () => {
    const fixture = createComponent();
    tutorA.next(tutor('A', 'Tutor A'));
    expect(params.observed).toBe(true);
    expect(sessionsA.observed).toBe(true);

    fixture.destroy();

    expect(params.observed).toBe(false);
    expect(sessionsA.observed).toBe(false);
  });

  it('Given_PendingTutorRequest_When_ComponentDestroyed_Then_CancelsTheRequest', () => {
    const fixture = createComponent();
    expect(tutorA.observed).toBe(true);

    fixture.destroy();

    expect(tutorA.observed).toBe(false);
  });

  it('Given_PendingProfileSave_When_ComponentDestroyed_Then_CancelsTheRequest', () => {
    const fixture = createComponent();
    const component = fixture.componentInstance;
    tutorA.next(tutor('A', 'Tutor A'));
    sessionsA.next([]);
    const pendingSave = new Subject<void>();
    vi.spyOn(TestBed.inject(TutorService), 'updateTutor').mockReturnValue(pendingSave);
    component.openEditProfile();
    component.editName.set('Tutor A Updated');
    component.editBio.set('A bio that is long enough to be valid.');

    component.saveProfile();
    expect(pendingSave.observed).toBe(true);
    fixture.destroy();

    expect(pendingSave.observed).toBe(false);
  });

  it('Given_SnapshotOnlyRoute_When_Initialized_Then_StillLoadsTutor', () => {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      imports: [TutorProfileComponent],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: { snapshot: { paramMap: { get: () => 'A' } } }
        }
      ]
    });
    const getSpy = vi.spyOn(TestBed.inject(TutorService), 'getTutorById').mockReturnValue(of(tutor('A', 'Tutor A')));
    vi.spyOn(TestBed.inject(SessionService), 'getBookedSessionsForTutor').mockReturnValue(of([]));

    const fixture = TestBed.createComponent(TutorProfileComponent);
    fixture.detectChanges();

    expect(getSpy).toHaveBeenCalledWith('A');
    expect(fixture.componentInstance.tutor()?.id).toBe('A');
  });
});
