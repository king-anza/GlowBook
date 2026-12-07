import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { environment } from '../../../environments/environment';
import { ConfirmationService } from '../../core/ui/confirmation.service';

import { AdminPage } from './admin.page';

describe('AdminPage', () => {
  it('loads operational data and approves a pending professional after confirmation', async () => {
    const confirmation = { confirm: vi.fn().mockResolvedValue(true) };
    await TestBed.configureTestingModule({
      imports: [AdminPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ConfirmationService, useValue: confirmation },
      ],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const page = TestBed.createComponent(AdminPage).componentInstance;
    const business = {
      id: 'business-1',
      tradingName: 'Glow Studio',
      description: 'Inclusive beauty services',
      isDemo: false,
      status: 'PendingReview',
      location: { suburb: 'Rosebank', city: 'Johannesburg', province: 'Gauteng' },
      staff: [],
    };
    http.expectOne(`${environment.apiUrl}/api/v1/admin/businesses/pending`).flush([business]);
    http.expectOne(`${environment.apiUrl}/api/v1/admin/businesses`).flush([]);
    http.expectOne((request) => request.url.endsWith('/api/v1/admin/users')).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/admin/bookings`).flush([]);
    http.expectOne((request) => request.url.endsWith('/api/v1/admin/audit-logs')).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/admin/reviews`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/admin/portfolio-images`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/admin/space-reports`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/admin/safety-cases`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/admin/experience-analytics?periodDays=30`).flush({
      periodDays: 30,
      searches: 0,
      successfulSearches: 0,
      searchSuccessPercent: 0,
      searchAbandonments: 0,
      bookingStarts: 0,
      bookingCompletions: 0,
      bookingConversionPercent: 0,
      repeatCustomers: 0,
      onboardingCompletions: 0,
      retentionDays: 90,
    });
    http.expectOne(`${environment.apiUrl}/api/v1/admin/product-feedback`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/admin/customer-insights?periodDays=90`).flush({
      periodDays: 90,
      averageRating: 0,
      ratingCount: 0,
      suggestions: 0,
      unsuccessfulSearches: 0,
      saves: 0,
      searchAbandonments: 0,
      cancellations: 0,
      repeatCustomers: 0,
      ratingDimensions: [],
      suggestionCategories: [],
      regions: [],
      seasonalPatterns: [],
    });
    http.expectOne(`${environment.apiUrl}/api/v1/admin/insight-backlog`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/admin/featured-placements`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/admin/commercial-insights?periodDays=30`).flush({
      planInterest: {},
      conceptInterest: {},
      featuredImpressions: 0,
      featuredClicks: 0,
      featuredClickThroughPercent: 0,
      analyticsPeriodDays: 30,
    });
    http.expectOne(`${environment.apiUrl}/api/v1/spaces`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/admin/discovery-collections`).flush([]);
    expect(page.loading()).toBe(false);
    page.rejectionReasons[business.id] = 'Registration and studio details were verified.';

    await page.approve(business);

    expect(confirmation.confirm).toHaveBeenCalled();
    const approval = http.expectOne(`${environment.apiUrl}/api/v1/admin/businesses/business-1/approve`);
    expect(approval.request.method).toBe('POST');
    approval.flush(null);
    expect(page.pendingBusinesses()).toEqual([]);
    expect(page.message()).toContain('approved');
    http.verify();
  });
});
