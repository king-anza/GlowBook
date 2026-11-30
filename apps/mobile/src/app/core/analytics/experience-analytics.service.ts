import { HttpClient } from '@angular/common/http';
import { inject, Injectable } from '@angular/core';

import { environment } from '../../../environments/environment';

export type ExperienceEvent =
  | 'SearchPerformed'
  | 'SearchSucceeded'
  | 'SearchNoResults'
  | 'SearchAbandoned'
  | 'BookingStarted'
  | 'BookingCompleted'
  | 'OnboardingCompleted'
  | 'FeaturedPlacementImpression'
  | 'FeaturedPlacementClick'
  | 'PlanComparisonViewed'
  | 'BusinessShared'
  | 'ServiceShared'
  | 'OpportunityShared';

@Injectable({ providedIn: 'root' })
export class ExperienceAnalyticsService {
  private readonly http = inject(HttpClient);

  record(eventType: ExperienceEvent, value = 0): void {
    this.http
      .post(`${environment.apiUrl}/api/v1/experience-events`, { eventType, value })
      .subscribe({ error: () => undefined });
  }
}
