import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { environment } from '../../../environments/environment';
import { ExperienceAnalyticsService } from '../../core/analytics/experience-analytics.service';
import { AuthService } from '../../core/auth/auth.service';

import { PricingPage } from './pricing.page';

describe('PricingPage', () => {
  it('compares plans and records non-binding professional interest', async () => {
    const auth = { hasRole: vi.fn().mockReturnValue(true), isAuthenticated: vi.fn().mockReturnValue(true) };
    const analytics = { record: vi.fn() };
    await TestBed.configureTestingModule({
      imports: [PricingPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: auth },
        { provide: ExperienceAnalyticsService, useValue: analytics },
      ],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const page = TestBed.createComponent(PricingPage).componentInstance;
    http.expectOne(`${environment.apiUrl}/api/v1/commercial/plans`).flush([
      {
        plan: 'Free',
        name: 'Free',
        previewMonthlyPrice: 0,
        summary: 'Core',
        features: [],
        available: true,
        notice: 'Available',
      },
      {
        plan: 'Growth',
        name: 'Growth',
        previewMonthlyPrice: 149,
        summary: 'Grow',
        features: [],
        available: false,
        notice: 'No charge',
      },
    ]);
    http.expectOne(`${environment.apiUrl}/api/v1/professional/commercial/plan-interest`).flush(null);
    http.expectOne(`${environment.apiUrl}/api/v1/commercial/concept-interests`).flush([]);
    page.registerPlanInterest('Growth');
    const request = http.expectOne(`${environment.apiUrl}/api/v1/professional/commercial/plan-interest/Growth`);
    expect(request.request.method).toBe('PUT');
    request.flush({ plan: 'Growth', updatedAtUtc: new Date().toISOString() });
    expect(page.selectedPlan()).toBe('Growth');
    expect(page.message()).toContain('Nothing has been charged');
    expect(analytics.record).toHaveBeenCalledWith('PlanComparisonViewed');
    http.verify();
  });
});
