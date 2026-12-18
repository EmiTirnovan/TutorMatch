import {
  StudentAnalyticsResponse,
  TutorAnalyticsResponse,
} from '../../../src/app/core/models/analytics.models';

export function studentAnalytics(overrides: Partial<StudentAnalyticsResponse> = {}): StudentAnalyticsResponse {
  return {
    period: '30d',
    granularity: 'Week',
    kpis: {
      totalSessions: 6,
      completedSessions: 3,
      upcomingSessions: 1,
      cancelledSessions: 1,
      lateCancelledSessions: 1,
      totalHoursLearned: 4.5,
      estimatedTotalSpent: 375,
      uniqueTutorsCount: 2,
      averageRatingGiven: 4,
    },
    sessionsOverTime: [
      { periodStart: '2026-06-01T00:00:00Z', label: '2026-06-01', sessionsCount: 2, completedCount: 1, hours: 1.5 },
      { periodStart: '2026-06-08T00:00:00Z', label: '2026-06-08', sessionsCount: 3, completedCount: 2, hours: 3 },
    ],
    byStatus: [
      { status: 'Booked', count: 1 },
      { status: 'Cancelled', count: 1 },
      { status: 'LateCancelled', count: 1 },
      { status: 'Completed', count: 3 },
    ],
    bySessionType: [
      { type: 'Online', count: 5 },
      { type: 'Physical', count: 1 },
    ],
    topSubjects: [
      { subject: 'Math', count: 2 },
      { subject: 'Physics', count: 1 },
    ],
    topTutors: [
      {
        tutorId: 'tutor-alpha',
        tutorName: 'Alpha Tutor',
        sessionsCount: 4,
        completedCount: 2,
        totalHours: 3,
        lastSessionAt: '2026-06-13T12:00:00Z',
        averageRatingGiven: 5,
      },
      {
        tutorId: 'tutor-beta',
        tutorName: 'Beta Tutor',
        sessionsCount: 2,
        completedCount: 1,
        totalHours: 1.5,
        lastSessionAt: null,
        averageRatingGiven: null,
      },
    ],
    ...overrides,
  };
}

export function emptyStudentAnalytics(period: StudentAnalyticsResponse['period'] = 'all'): StudentAnalyticsResponse {
  return studentAnalytics({
    period,
    kpis: {
      totalSessions: 0,
      completedSessions: 0,
      upcomingSessions: 0,
      cancelledSessions: 0,
      lateCancelledSessions: 0,
      totalHoursLearned: 0,
      estimatedTotalSpent: 0,
      uniqueTutorsCount: 0,
      averageRatingGiven: null,
    },
    sessionsOverTime: [],
    topSubjects: [],
    topTutors: [],
  });
}

export function tutorAnalytics(overrides: Partial<TutorAnalyticsResponse> = {}): TutorAnalyticsResponse {
  return {
    period: '30d',
    granularity: 'Week',
    kpis: {
      totalSessions: 5,
      completedSessions: 3,
      upcomingSessions: 1,
      cancelledSessions: 0,
      lateCancelledSessions: 1,
      completionRatePercent: 75,
      totalHoursTaught: 4,
      estimatedEarnings: 400,
      totalDonationsReceived: 0,
      uniqueStudentsCount: 2,
      averageRating: 3.5,
      ratingsCount: 2,
    },
    sessionsAndEarningsOverTime: [
      { periodStart: '2026-06-01T00:00:00Z', label: '2026-06-01', completedSessions: 1, hoursTaught: 1, estimatedEarnings: 100 },
      { periodStart: '2026-06-08T00:00:00Z', label: '2026-06-08', completedSessions: 2, hoursTaught: 3, estimatedEarnings: 300 },
    ],
    byStatus: [
      { status: 'Booked', count: 1 },
      { status: 'Cancelled', count: 0 },
      { status: 'LateCancelled', count: 1 },
      { status: 'Completed', count: 3 },
    ],
    bySessionType: [
      { type: 'Online', count: 4 },
      { type: 'Physical', count: 1 },
    ],
    ratingDistribution: [1, 2, 3, 4, 5].map((stars) => ({ stars, count: stars === 2 || stars === 5 ? 1 : 0 })),
    topStudents: [
      {
        studentId: 'student-ana',
        studentName: 'Ana Student',
        sessionsCount: 4,
        completedCount: 2,
        totalHours: 3,
        lastSessionAt: '2026-06-13T12:00:00Z',
      },
      {
        studentId: 'student-bob',
        studentName: 'Bob Student',
        sessionsCount: 1,
        completedCount: 1,
        totalHours: 1,
        lastSessionAt: '2026-06-14T12:00:00Z',
      },
    ],
    ...overrides,
  };
}

export function emptyTutorAnalytics(period: TutorAnalyticsResponse['period'] = 'all'): TutorAnalyticsResponse {
  return tutorAnalytics({
    period,
    kpis: {
      totalSessions: 0,
      completedSessions: 0,
      upcomingSessions: 0,
      cancelledSessions: 0,
      lateCancelledSessions: 0,
      completionRatePercent: 0,
      totalHoursTaught: 0,
      estimatedEarnings: 0,
      totalDonationsReceived: 0,
      uniqueStudentsCount: 0,
      averageRating: null,
      ratingsCount: 0,
    },
    sessionsAndEarningsOverTime: [],
    topStudents: [],
  });
}
