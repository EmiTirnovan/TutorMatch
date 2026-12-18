export type AnalyticsPeriod = '30d' | '90d' | '12m' | 'all';

export interface AnalyticsPeriodOption {
  value: AnalyticsPeriod;
  label: string;
}

export const ANALYTICS_PERIODS: readonly AnalyticsPeriodOption[] = [
  { value: '30d', label: '30 days' },
  { value: '90d', label: '3 months' },
  { value: '12m', label: '12 months' },
  { value: 'all', label: 'All time' },
];

export const DEFAULT_ANALYTICS_PERIOD: AnalyticsPeriod = '30d';

export type AnalyticsGranularity = 'Week' | 'Month';

export interface StatusCount {
  status: 'Booked' | 'Cancelled' | 'LateCancelled' | 'Completed';
  count: number;
}

export interface SessionTypeCount {
  type: 'Online' | 'Physical';
  count: number;
}

export interface SubjectCount {
  subject: string;
  count: number;
}

export interface RatingDistribution {
  stars: number;
  count: number;
}

export interface StudentKpis {
  totalSessions: number;
  completedSessions: number;
  upcomingSessions: number;
  cancelledSessions: number;
  lateCancelledSessions: number;
  totalHoursLearned: number;
  estimatedTotalSpent: number;
  uniqueTutorsCount: number;
  averageRatingGiven: number | null;
}

export interface StudentSessionsOverTime {
  periodStart: string;
  label: string;
  sessionsCount: number;
  completedCount: number;
  hours: number;
}

export interface TopTutor {
  tutorId: string;
  tutorName: string;
  sessionsCount: number;
  completedCount: number;
  totalHours: number;
  lastSessionAt: string | null;
  averageRatingGiven: number | null;
}

export interface StudentAnalyticsResponse {
  period: AnalyticsPeriod;
  granularity: AnalyticsGranularity;
  kpis: StudentKpis;
  sessionsOverTime: StudentSessionsOverTime[];
  byStatus: StatusCount[];
  bySessionType: SessionTypeCount[];
  topSubjects: SubjectCount[];
  topTutors: TopTutor[];
}

export interface TutorKpis {
  totalSessions: number;
  completedSessions: number;
  upcomingSessions: number;
  cancelledSessions: number;
  lateCancelledSessions: number;
  completionRatePercent: number;
  totalHoursTaught: number;
  estimatedEarnings: number;
  totalDonationsReceived: number;
  uniqueStudentsCount: number;
  averageRating: number | null;
  ratingsCount: number;
}

export interface TutorSessionsAndEarnings {
  periodStart: string;
  label: string;
  completedSessions: number;
  hoursTaught: number;
  estimatedEarnings: number;
}

export interface TopStudent {
  studentId: string;
  studentName: string;
  sessionsCount: number;
  completedCount: number;
  totalHours: number;
  lastSessionAt: string | null;
}

export interface TutorAnalyticsResponse {
  period: AnalyticsPeriod;
  granularity: AnalyticsGranularity;
  kpis: TutorKpis;
  sessionsAndEarningsOverTime: TutorSessionsAndEarnings[];
  byStatus: StatusCount[];
  bySessionType: SessionTypeCount[];
  ratingDistribution: RatingDistribution[];
  topStudents: TopStudent[];
}

export const STATUS_LABELS: Record<StatusCount['status'], string> = {
  Booked: 'Booked',
  Completed: 'Completed',
  Cancelled: 'Cancelled',
  LateCancelled: 'Late cancelled',
};
