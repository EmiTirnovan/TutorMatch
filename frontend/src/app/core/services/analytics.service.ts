import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable } from 'rxjs';
import {
  AnalyticsPeriod,
  StudentAnalyticsResponse,
  TutorAnalyticsResponse,
} from '../models/analytics.models';

@Injectable({
  providedIn: 'root',
})
export class AnalyticsService {
  private readonly http = inject(HttpClient);
  private readonly baseUrl = '/api/analytics';

  getStudentAnalytics(period: AnalyticsPeriod): Observable<StudentAnalyticsResponse> {
    return this.http.get<StudentAnalyticsResponse>(`${this.baseUrl}/student`, {
      params: new HttpParams().set('period', period),
    });
  }

  getTutorAnalytics(period: AnalyticsPeriod): Observable<TutorAnalyticsResponse> {
    return this.http.get<TutorAnalyticsResponse>(`${this.baseUrl}/tutor`, {
      params: new HttpParams().set('period', period),
    });
  }
}
