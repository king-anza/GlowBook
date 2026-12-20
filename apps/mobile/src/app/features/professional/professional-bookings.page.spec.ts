import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { environment } from '../../../environments/environment';
import { AuthService } from '../../core/auth/auth.service';
import { ConfirmationService } from '../../core/ui/confirmation.service';

import { ProfessionalBookingsPage } from './professional-bookings.page';

describe('ProfessionalBookingsPage', () => {
  const url = `${environment.apiUrl}/api/v1/professional/bookings`;

  async function setup(signedIn = true) {
    await TestBed.configureTestingModule({
      imports: [ProfessionalBookingsPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: AuthService, useValue: { isAuthenticated: () => signedIn } },
        { provide: ConfirmationService, useValue: { confirm: vi.fn() } },
      ],
    }).compileComponents();
    const fixture = TestBed.createComponent(ProfessionalBookingsPage);
    const page = fixture.componentInstance;
    const http = TestBed.inject(HttpTestingController);
    return { fixture, page, http };
  }

  it('does not request studio data before sign-in', async () => {
    const { page, http } = await setup(false);
    page.load();
    http.expectNone(url);
    expect(page.loading()).toBe(false);
    expect(page.bookings()).toEqual([]);
    http.verify();
  });

  it('ends the loading state on a stalled request and allows retry', async () => {
    vi.useFakeTimers();
    try {
      const { page, http } = await setup();
      const slow = http.expectOne(url);
      await vi.advanceTimersByTimeAsync(15_000);
      expect(slow.cancelled).toBe(true);
      expect(page.loading()).toBe(false);
      expect(page.error()).toContain('took too long');
      page.load();
      http.expectOne(url).flush([]);
      expect(page.error()).toBeNull();
      http.verify();
    } finally {
      vi.useRealTimers();
    }
  });

  it('rejects an unexpected response without leaving refresh disabled', async () => {
    const { page, http } = await setup();
    http.expectOne(url).flush({ unexpected: true });
    expect(page.loading()).toBe(false);
    expect(page.error()).toContain('unexpected response');
    http.verify();
  });

  it('loads appointments and normalizes numeric and string statuses', async () => {
    const { page, http } = await setup();
    expect(page.loading()).toBe(true);
    const booking = {
      id: 'one',
      serviceName: 'Braids',
      staffName: 'Nomsa',
      startUtc: '2026-12-15T09:00:00Z',
      concurrencyToken: 'version',
    };
    const pending = { ...booking, status: 0 };
    const confirmed = { ...booking, id: 'two', status: 'Confirmed' };
    const request = http.expectOne(url);
    request.flush([pending, confirmed]);
    const statuses = page.bookings().map((item) => item.status);
    expect(statuses).toEqual(['Pending', 'Confirmed']);
    expect(page.loading()).toBe(false);
    expect(page.error()).toBeNull();
    http.verify();
  });

  it('reports a failed request and recovers on retry', async () => {
    const { page, http } = await setup();
    const traceId = '12345678-1234-1234-1234-123456789012';
    const request = http.expectOne(url);
    request.flush({ traceId }, { status: 500, statusText: 'Server Error' });
    expect(page.error()).toContain('HTTP 500');
    expect(page.error()).toContain(traceId);
    expect(page.loading()).toBe(false);
    page.load();
    http.expectOne(url).flush([]);
    expect(page.error()).toBeNull();
    expect(page.bookings()).toEqual([]);
    http.verify();
  });

  it('shows a permission error and does not retry automatically', async () => {
    const { page, http } = await setup();
    const request = http.expectOne(url);
    request.flush({}, { status: 403, statusText: 'Forbidden' });
    expect(page.error()).toContain('permission');
    expect(page.loading()).toBe(false);
    http.verify();
  });
});
