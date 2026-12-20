import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter, Router } from '@angular/router';

import { environment } from '../../../environments/environment';
import { ExperienceAnalyticsService } from '../../core/analytics/experience-analytics.service';
import { NetworkStatusService } from '../../core/network/network-status.service';

import { BookPage } from './book.page';

describe('BookPage', () => {
  it('loads server slots and submits a generated idempotency key', async () => {
    await TestBed.configureTestingModule({
      imports: [BookPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ExperienceAnalyticsService, useValue: { record: vi.fn() } },
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: convertToParamMap({ staffId: 'staff-1', offeringId: 'offering-1' }),
              queryParamMap: convertToParamMap({
                business: 'Glow Studio',
                service: 'Silk press',
                professional: 'Customer Test',
                duration: '30',
                price: '340',
              }),
            },
          },
        },
      ],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const router = TestBed.inject(Router);
    vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    const page = TestBed.createComponent(BookPage).componentInstance;
    const tomorrow = new Date();
    tomorrow.setDate(tomorrow.getDate() + 1);
    tomorrow.setHours(9, 0, 0, 0);
    const end = new Date(tomorrow);
    end.setMinutes(end.getMinutes() + 30);
    const dateKey = `${tomorrow.getFullYear()}-${String(tomorrow.getMonth() + 1).padStart(2, '0')}-${String(tomorrow.getDate()).padStart(2, '0')}`;
    const slot = { startUtc: tomorrow.toISOString(), endUtc: end.toISOString() };
    http
      .expectOne((request) => request.url.endsWith('/api/v1/offerings/offering-1/booking-options'))
      .flush({
        timeZone: 'Africa/Johannesburg',
        cancellationPolicy: 'Cancel at least 24 hours before.',
        professionals: [
          {
            offeringId: 'offering-1',
            staffId: 'staff-1',
            staffName: 'Customer Test',
            earliestStartUtc: slot.startUtc,
            basePrice: 350.15,
            depositAmount: 50,
            estimatedExtras: 'Long hair may cost more.',
            addOns: [{ id: 'addon-1', name: 'Deep conditioning', price: 80.1 }],
          },
        ],
      });
    http.expectOne((request) => request.url.endsWith('/api/v1/staff/staff-1/availability')).flush([slot]);
    expect(page.availableDates()).toEqual([dateKey]);
    expect(page.selectedDate()).toBe(dateKey);
    expect(page.slotsForSelectedDate()).toEqual([slot]);

    expect(page.baseEstimate()).toBe(350.15);
    expect(page.estimatedTotal()).toBe(350.15);
    expect(page.currentOption()?.depositAmount).toBe(50);
    expect(page.currentOption()?.estimatedExtras).toContain('Long hair');
    expect(page.cancellationPolicy()).toBe('Cancel at least 24 hours before.');
    page.toggleAddOn('addon-1', true);
    expect(page.selectedAddOns().map((item) => item.id)).toEqual(['addon-1']);
    expect(page.estimatedTotal()).toBe(430.25);

    page.book(slot);

    const booking = http.expectOne(`${environment.apiUrl}/api/v1/bookings`);
    expect(booking.request.body.offeringId).toBe('offering-1');
    expect(booking.request.body.addOnIds).toEqual(['addon-1']);
    expect(booking.request.body.idempotencyKey).toMatch(/^[0-9a-f-]{36}$/i);
    booking.flush({}, { status: 403, statusText: 'Forbidden' });
    expect(page.error()).toContain('account permissions');
    expect(router.navigateByUrl).not.toHaveBeenCalled();

    page.book(slot);
    http.expectOne(`${environment.apiUrl}/api/v1/bookings`).flush({});
    expect(router.navigateByUrl).toHaveBeenCalledWith('/bookings');
    TestBed.inject(NetworkStatusService).online.set(false);
    page.book(slot);
    http.expectNone(`${environment.apiUrl}/api/v1/bookings`);
    expect(page.error()).toContain('Nothing was queued');
    http.verify();
  });

  it('submits a concurrency-safe reschedule and supports waitlist opt-in', async () => {
    await TestBed.configureTestingModule({
      imports: [BookPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ExperienceAnalyticsService, useValue: { record: vi.fn() } },
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              paramMap: convertToParamMap({ staffId: 'staff-1', offeringId: 'offering-1' }),
              queryParamMap: convertToParamMap({ reschedule: 'booking-1', concurrency: 'version-1' }),
            },
          },
        },
      ],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const router = TestBed.inject(Router);
    vi.spyOn(router, 'navigateByUrl').mockResolvedValue(true);
    const page = TestBed.createComponent(BookPage).componentInstance;
    const start = new Date(Date.now() + 3 * 86_400_000);
    start.setUTCHours(7, 0, 0, 0);
    const slot = { startUtc: start.toISOString(), endUtc: new Date(start.getTime() + 3_600_000).toISOString() };
    http
      .expectOne((request) => request.url.includes('/booking-options'))
      .flush({ timeZone: 'Africa/Johannesburg', professionals: [] });
    http.expectOne((request) => request.url.includes('/availability')).flush([slot]);

    page.book(slot);
    const reschedule = http.expectOne(`${environment.apiUrl}/api/v1/bookings/booking-1/reschedule`);
    expect(reschedule.request.body).toEqual({ startUtc: slot.startUtc, concurrencyToken: 'version-1' });
    reschedule.flush(null);
    expect(router.navigateByUrl).toHaveBeenCalledWith('/bookings?rescheduled=true');

    page.joinWaitlist();
    const waitlist = http.expectOne(`${environment.apiUrl}/api/v1/bookings/waitlist`);
    expect(waitlist.request.body.offeringId).toBe('offering-1');
    waitlist.flush({});
    expect(page.waitlistMessage()).toContain('first-joined order');
    http.verify();
  });
});
