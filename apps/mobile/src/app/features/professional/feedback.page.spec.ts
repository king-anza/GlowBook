import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { environment } from '../../../environments/environment';

import { ProfessionalFeedbackPage } from './feedback.page';

describe('ProfessionalFeedbackPage', () => {
  it('submits a structured provider trend', async () => {
    await TestBed.configureTestingModule({
      imports: [ProfessionalFeedbackPage],
      providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([])],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const page = TestBed.createComponent(ProfessionalFeedbackPage).componentInstance;
    page.setKind('Trend');
    page.form.setValue({
      category: 'SeasonalChange',
      details: 'Clients are asking for graduation makeup earlier than last year.',
    });

    page.submit();

    const request = http.expectOne(`${environment.apiUrl}/api/v1/professional/feedback/trends`);
    expect(request.request.body).toEqual({
      category: 'SeasonalChange',
      details: 'Clients are asking for graduation makeup earlier than last year.',
    });
    request.flush({}, { status: 202, statusText: 'Accepted' });
    expect(page.message()).toContain('recorded');
    http.verify();
  });
});
