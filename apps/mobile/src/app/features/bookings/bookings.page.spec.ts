import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { environment } from '../../../environments/environment';
import { ConfirmationService } from '../../core/ui/confirmation.service';

import { BookingsPage } from './bookings.page';

describe('BookingsPage', () => {
  it('cancels with the current concurrency token and reloads private data', async () => {
    const confirmation = { confirm: vi.fn().mockResolvedValue(true) };
    await TestBed.configureTestingModule({
      imports: [BookingsPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ConfirmationService, useValue: confirmation },
      ],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const page = TestBed.createComponent(BookingsPage).componentInstance;
    expect(page.loading()).toBe(true);
    const booking = {
      id: 'booking-1',
      businessName: 'Glow Studio',
      serviceName: 'Silk press',
      staffName: 'Lerato',
      startUtc: '2026-11-10T07:00:00Z',
      status: 'Confirmed',
      concurrencyToken: 'version-1',
      staffMemberId: 'staff-1',
      offeringId: 'offering-1',
      price: 350,
      durationMinutes: 60,
      timeZone: 'Africa/Johannesburg',
      cancellationPolicy: 'Cancel 24 hours ahead.',
    };
    http.expectOne(`${environment.apiUrl}/api/v1/bookings`).flush([{ ...booking, status: 1 }]);
    http.expectOne(`${environment.apiUrl}/api/v1/bookings/waitlist`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/reviews`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/bookings/surveys`).flush([]);
    expect(page.loading()).toBe(false);

    expect(page.bookings()[0].status).toBe('Confirmed');
    await page.cancel(page.bookings()[0]);

    expect(confirmation.confirm).toHaveBeenCalledWith('Cancel this booking?', expect.any(String), 'Cancel booking');

    const cancellation = http.expectOne(`${environment.apiUrl}/api/v1/bookings/booking-1/cancel`);
    expect(cancellation.request.body).toEqual({ reason: null, concurrencyToken: 'version-1' });
    cancellation.flush(null);
    http.expectOne(`${environment.apiUrl}/api/v1/bookings`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/bookings/waitlist`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/reviews`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/bookings/surveys`).flush([]);
    expect(page.bookings()).toEqual([]);
    http.verify();
  });

  it('rejects stale refresh responses and retries after a stalled booking request', async () => {
    await TestBed.configureTestingModule({
      imports: [BookingsPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]),
        { provide: ConfirmationService, useValue: { confirm: vi.fn() } }],
    }).compileComponents();
    vi.useFakeTimers();
    try {
      const http = TestBed.inject(HttpTestingController);
      const page = TestBed.createComponent(BookingsPage).componentInstance;
      const url = `${environment.apiUrl}/api/v1/bookings`;
      const flushExtras = () => {
        for (const path of ['/bookings/waitlist', '/reviews', '/bookings/surveys'])
          http.expectOne(`${environment.apiUrl}/api/v1${path}`).flush([]);
      };
      const outdated = http.expectOne(url);
      flushExtras();
      page.load();
      expect(outdated.cancelled).toBe(true);
      const stalled = http.expectOne(url);
      flushExtras();
      await vi.advanceTimersByTimeAsync(15_000);
      expect(stalled.cancelled).toBe(true);
      expect(page.loading()).toBe(false);
      expect(page.error()).toContain('took too long');
      page.load();
      http.expectOne(url).flush([]);
      flushExtras();
      expect(page.loading()).toBe(false);
      expect(page.error()).toBeNull();
      http.verify();
    } finally {
      vi.useRealTimers();
    }
  });

  it('submits the assigned three-question post-booking survey', async () => {
    await TestBed.configureTestingModule({
      imports: [BookingsPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ConfirmationService, useValue: { confirm: vi.fn() } },
      ],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const page = TestBed.createComponent(BookingsPage).componentInstance;
    http.expectOne(`${environment.apiUrl}/api/v1/bookings`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/bookings/waitlist`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/reviews`).flush([]);
    const survey = {
      bookingId: 'booking-2',
      variant: 2 as const,
      submitted: false,
      discoverySource: null,
      priceExperience: null,
      providerChoiceReason: null,
      bookingHesitation: null,
      nextDesiredService: null,
      submittedAtUtc: null,
    };
    http.expectOne(`${environment.apiUrl}/api/v1/bookings/surveys`).flush([survey]);
    page.surveyPriceExperiences[survey.bookingId] = 'AsExpected';
    page.surveyHesitations[survey.bookingId] = 'None';
    page.surveyNextServices[survey.bookingId] = '  Gel manicure  ';

    page.submitSurvey(survey);

    const request = http.expectOne(`${environment.apiUrl}/api/v1/bookings/booking-2/survey`);
    expect(request.request.body).toEqual({
      variant: 2,
      discoverySource: null,
      priceExperience: 'AsExpected',
      providerChoiceReason: null,
      bookingHesitation: 'None',
      nextDesiredService: 'Gel manicure',
    });
    request.flush({ ...survey, submitted: true, submittedAtUtc: '2026-12-07T08:00:00Z' });
    expect(page.surveyFor('booking-2')?.submitted).toBe(true);
    http.verify();
  });
});
