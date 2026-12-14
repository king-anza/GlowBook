import { provideHttpClient } from '@angular/common/http';
import { provideHttpClientTesting } from '@angular/common/http/testing';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';

import { AppComponent } from './app.component';

describe('AppComponent', () => {
  it('should create the app', async () => {
    await TestBed.configureTestingModule({
      imports: [AppComponent],
      providers: [provideRouter([]), provideHttpClient(), provideHttpClientTesting()],
    }).compileComponents();

    const fixture = TestBed.createComponent(AppComponent);
    const app = fixture.componentInstance;
    expect(app).toBeTruthy();
    const role = vi.spyOn(app.auth, 'hasRole');
    role.mockImplementation((name) => name === 'Professional');
    expect(app.bookingDestination().route).toBe('/professional/bookings');
    role.mockImplementation((name) => name === 'Customer');
    expect(app.bookingDestination().route).toBe('/bookings');
    role.mockRestore();
  });
});
