import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { environment } from '../../../environments/environment';

import { SafetyPage } from './safety.page';

describe('SafetyPage', () => {
  it('loads transparent case statuses and submits a prefilled booking dispute', async () => {
    await TestBed.configureTestingModule({
      imports: [SafetyPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const page = TestBed.createComponent(SafetyPage).componentInstance;
    http.expectOne(`${environment.apiUrl}/api/v1/safety/cases`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/safety/blocks/businesses`).flush([]);
    page.form.setValue({
      subjectType: 'Booking',
      subjectId: '11111111-1111-1111-1111-111111111111',
      category: 'BookingDispute',
      details: 'The service outcome differed from the confirmed booking.',
    });

    page.submit();

    const request = http.expectOne(`${environment.apiUrl}/api/v1/safety/cases`);
    expect(request.request.method).toBe('POST');
    request.flush({
      id: 'case-1',
      subjectType: 'Booking',
      subjectId: page.form.controls.subjectId.value,
      subjectLabel: 'Silk press',
      category: 'BookingDispute',
      status: 'Submitted',
      priority: 'High',
      resolution: 'None',
      details: page.form.controls.details.value,
      decisionReason: null,
      createdAtUtc: '2026-11-29T08:00:00Z',
      updatedAtUtc: '2026-11-29T08:00:00Z',
    });
    expect(page.cases()[0]?.status).toBe('Submitted');
    http.verify();
  });
});
