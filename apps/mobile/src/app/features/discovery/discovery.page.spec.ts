import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { environment } from '../../../environments/environment';
import { ExperienceAnalyticsService } from '../../core/analytics/experience-analytics.service';
import { AuthService } from '../../core/auth/auth.service';

import { DiscoveryPage } from './discovery.page';

describe('DiscoveryPage', () => {
  it('loads categories and sends the selected discovery filters', async () => {
    await TestBed.configureTestingModule({
      imports: [DiscoveryPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ExperienceAnalyticsService, useValue: { record: vi.fn() } },
      ],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const fixture = TestBed.createComponent(DiscoveryPage);
    const page = fixture.componentInstance;
    expect(page.loading()).toBe(true);
    http.expectOne(`${environment.apiUrl}/api/v1/categories`).flush([{ id: 'category-id', name: 'Hair' }]);
    http.expectOne(`${environment.apiUrl}/api/v1/discovery/collections`).flush([]);
    http
      .expectOne((request) => request.url.endsWith('/api/v1/businesses'))
      .flush({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    expect(page.loading()).toBe(false);
    page.search = 'Glow';
    page.categoryId = 'category-id';
    page.province = 'Gauteng';
    page.city = 'Johannesburg';
    page.suburb = 'Sandton';
    page.minPrice = 100;
    page.maxPrice = 500;
    page.locationCoordinates.set({ latitude: -33.9608, longitude: 25.6022 });
    page.radiusKm = 10;
    page.load();
    const request = http.expectOne(
      (candidate) =>
        candidate.url.endsWith('/api/v1/businesses') && candidate.params.get('categoryId') === 'category-id',
    );
    expect(request.request.params.get('province')).toBe('Gauteng');
    expect(request.request.params.get('minPrice')).toBe('100');
    expect(request.request.params.get('latitude')).toBe('-33.9608');
    expect(request.request.params.get('longitude')).toBe('25.6022');
    expect(request.request.params.get('radiusKm')).toBe('10');
    expect(request.request.params.get('sort')).toBe('recommended');
    expect(page.activeFilterCount).toBe(8);
    request.flush({ items: [], page: 1, pageSize: 20, totalCount: 21 });
    page.nextPage();
    const next = http.expectOne((candidate) => candidate.params.get('page') === '2');
    next.flush({ items: [], page: 2, pageSize: 20, totalCount: 21 });
    expect(page.currentPage()).toBe(2);
    page.load();
    http
      .expectOne((candidate) => candidate.params.get('page') === '1')
      .flush({}, { status: 503, statusText: 'Unavailable' });
    expect(page.error()).toContain('could not load');
    expect(page.loading()).toBe(false);
    page.clearSearch();
    expect(page.activeFilterCount).toBe(0);
    http
      .expectOne(
        (candidate) => candidate.url.endsWith('/api/v1/businesses') && candidate.params.get('sort') === 'recommended',
      )
      .flush({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    http.verify();
  });
});

describe('DiscoveryPage personal discovery', () => {
  it('persists and removes a private saved salon for an authenticated user', async () => {
    await TestBed.configureTestingModule({
      imports: [DiscoveryPage],
      providers: [
        provideHttpClient(),
        provideHttpClientTesting(),
        provideRouter([]),
        { provide: ExperienceAnalyticsService, useValue: { record: vi.fn() } },
        { provide: AuthService, useValue: { isAuthenticated: vi.fn().mockReturnValue(true) } },
      ],
    }).compileComponents();
    const http = TestBed.inject(HttpTestingController);
    const page = TestBed.createComponent(DiscoveryPage).componentInstance;
    http.expectOne(`${environment.apiUrl}/api/v1/categories`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/discovery/saved`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/discovery/recent`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/safety/blocks/businesses`).flush([]);
    http.expectOne(`${environment.apiUrl}/api/v1/discovery/collections`).flush([]);
    http
      .expectOne((request) => request.url.endsWith('/api/v1/businesses'))
      .flush({ items: [], page: 1, pageSize: 20, totalCount: 0 });
    const business = { id: 'salon-1' } as never;
    page.toggleSaved(business);
    http.expectOne(`${environment.apiUrl}/api/v1/discovery/saved/salon-1`).flush(null);
    expect(page.savedIds().has('salon-1')).toBe(true);
    page.toggleSaved(business);
    const removal = http.expectOne(`${environment.apiUrl}/api/v1/discovery/saved/salon-1`);
    expect(removal.request.method).toBe('DELETE');
    removal.flush(null);
    expect(page.savedIds().has('salon-1')).toBe(false);
    http.verify();
  });
});
