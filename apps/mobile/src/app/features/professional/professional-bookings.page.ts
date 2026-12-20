import { DatePipe } from '@angular/common';
import { HttpClient, type HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { IonButton, IonContent, IonHeader, IonTitle, IonToolbar } from '@ionic/angular';

import { finalize, timeout, TimeoutError } from 'rxjs';

import { environment } from '../../../environments/environment';
import { AuthService } from '../../core/auth/auth.service';
import { ConfirmationService } from '../../core/ui/confirmation.service';
import { FeedbackBannerComponent } from '../../core/ui/feedback-banner.component';

import { ProfessionalNavComponent } from './professional-nav.component';

interface Booking {
  id: string;
  serviceName: string;
  staffName: string;
  startUtc: string;
  status: string;
  concurrencyToken: string;
}

type BookingResponse = Omit<Booking, 'status'> & { status: string | number };

const bookingStatuses = ['Pending', 'Confirmed', 'Rejected', 'Cancelled', 'Completed', 'NoShow'];

@Component({
  selector: 'app-professional-bookings',
  templateUrl: './professional-bookings.page.html',
  imports: [
    DatePipe,
    RouterLink,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonContent,
    IonButton,
    FeedbackBannerComponent,
    ProfessionalNavComponent,
  ],
})
export class ProfessionalBookingsPage {
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);
  readonly signedIn = this.auth.isAuthenticated;
  private readonly http = inject(HttpClient);
  private readonly confirmation = inject(ConfirmationService);
  private readonly route = inject(ActivatedRoute);
  readonly highlightedId = this.route.snapshot.queryParamMap.get('booking');
  readonly bookings = signal<Booking[]>([]);
  readonly message = signal<string | null>(null);
  readonly error = signal<string | null>(null);
  readonly loading = signal(false);
  private entered = false;
  readonly busyId = signal<string | null>(null);
  constructor() {
    this.load();
  }
  ionViewWillEnter(): void {
    if (this.entered) this.load();
    this.entered = true;
  }
  async act(booking: Booking, action: string): Promise<void> {
    if (!this.signedIn() || this.busyId()) return;
    if (['reject', 'cancel', 'no-show'].includes(action)) {
      const labels: Record<string, string> = {
        reject: 'Reject booking',
        cancel: 'Cancel booking',
        'no-show': 'Mark no-show',
      };
      if (
        !(await this.confirmation.confirm(
          `${labels[action]}?`,
          'This status change is recorded and the client will be notified.',
          labels[action],
        ))
      )
        return;
    }
    if (this.busyId()) return;
    this.busyId.set(booking.id);
    this.message.set(null);
    this.error.set(null);
    this.http
      .post(`${environment.apiUrl}/api/v1/professional/bookings/${booking.id}/${action}`, {
        reason: null,
        concurrencyToken: booking.concurrencyToken,
      })
      .subscribe({
        next: () => {
          const messages: Record<string, string> = {
            confirm: 'Booking confirmed.',
            reject: 'Booking rejected.',
            complete: 'Booking completed.',
            cancel: 'Booking cancelled.',
            'no-show': 'Booking marked as no-show.',
          };
          this.message.set(messages[action] ?? 'Booking updated.');
          this.busyId.set(null);
          this.load();
        },
        error: (error: HttpErrorResponse) => {
          this.error.set(
            error.status === 409 ? 'The booking changed. Refresh and try again.' : this.describeError(error),
          );
          this.busyId.set(null);
        },
      });
  }
  load(): void {
    if (!this.signedIn()) {
      this.bookings.set([]);
      this.error.set(null);
      this.message.set(null);
      return;
    }
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set(null);
    this.http.get<BookingResponse[]>(`${environment.apiUrl}/api/v1/professional/bookings`).pipe(
      timeout({ first: 15_000 }),
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.loading.set(false)),
    ).subscribe({
      next: (items) => {
        if (!this.signedIn()) return;
        if (!Array.isArray(items)) {
          this.error.set('The booking service returned an unexpected response. Please try again.');
          return;
        }
        this.bookings.set(
          items.map((item) => ({
            ...item,
            status: typeof item.status === 'number' ? (bookingStatuses[item.status] ?? 'Unknown') : item.status,
          })),
        );
      },
      error: (error: HttpErrorResponse | TimeoutError) => {
        if (!this.signedIn()) return;
        this.error.set(error instanceof TimeoutError
          ? 'The booking service took too long to respond. Please try again.'
          : this.describeError(error));
      },
    });
  }

  private describeError(error: HttpErrorResponse): string {
    if (error.status === 401) return 'Your session has expired. Sign in again to manage studio bookings.';
    if (error.status === 403) return 'This account does not have permission to manage studio bookings.';
    if (error.status === 0) return 'Could not reach the booking service. Check your connection and try again.';
    const trace = error.error?.traceId;
    const reference = typeof trace === 'string' && /^[a-f0-9-]{36}$/i.test(trace) ? ` Reference: ${trace}.` : '';
    return `Studio bookings could not be loaded (HTTP ${error.status}). Please try again.${reference}`;
  }
}
