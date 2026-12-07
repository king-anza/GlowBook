import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';

import { environment } from '../../../environments/environment';

import { FeedbackPage } from './feedback.page';

describe('FeedbackPage', () => {
  it('preserves explicit search context in a missing-result report', async () => {
    await TestBed.configureTestingModule({
      imports: [FeedbackPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: {
              queryParamMap: convertToParamMap({
                kind: 'SearchGap',
                searchTerm: 'starter locs',
                city: 'Gqeberha',
                minimumPrice: '200',
                maximumPrice: '800',
              }),
            },
          },
        },
      ],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const page = TestBed.createComponent(FeedbackPage).componentInstance;
    http.expectOne(`${environment.apiUrl}/api/v1/feedback/proposals`).flush([]);
    page.form.patchValue({
      category: 'Specialist',
      details: 'I could not find a loc specialist with weekend availability.',
    });

    page.submit();

    const request = http.expectOne(`${environment.apiUrl}/api/v1/feedback/search-gaps`);
    expect(request.request.body).toEqual({
      category: 'Specialist',
      details: 'I could not find a loc specialist with weekend availability.',
      searchTerm: 'starter locs',
      city: 'Gqeberha',
      minimumPrice: 200,
      maximumPrice: 800,
    });
    request.flush({}, { status: 202, statusText: 'Accepted' });
    expect(page.message()).toContain('recorded');
    http.verify();
  });

  it('does not send an inverted search price range', async () => {
    await TestBed.configureTestingModule({
      imports: [FeedbackPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        {
          provide: ActivatedRoute,
          useValue: {
            snapshot: { queryParamMap: convertToParamMap({ kind: 'SearchGap' }) },
          },
        },
      ],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const page = TestBed.createComponent(FeedbackPage).componentInstance;
    http.expectOne(`${environment.apiUrl}/api/v1/feedback/proposals`).flush([]);
    page.form.patchValue({
      details: 'I could not find an option within this price range.',
      minimumPrice: 900,
      maximumPrice: 300,
    });

    page.submit();

    http.expectNone(`${environment.apiUrl}/api/v1/feedback/search-gaps`);
    expect(page.error()).toContain('minimum price');
    expect(page.busy()).toBe(false);
    http.verify();
  });
});
