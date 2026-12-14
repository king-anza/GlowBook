import { DatePipe } from '@angular/common';
import { HttpClient, type HttpErrorResponse } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { ActivatedRoute } from '@angular/router';
import { IonButton, IonContent, IonHeader, IonTitle, IonToolbar } from '@ionic/angular';

import { environment } from '../../../environments/environment';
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
    if (this.busyId()) return;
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
    if (this.loading()) return;
    this.loading.set(true);
    this.error.set(null);
    this.http.get<BookingResponse[]>(`${environment.apiUrl}/api/v1/professional/bookings`).subscribe({
      next: (items) => {
        this.bookings.set(
          items.map((item) => ({
            ...item,
            status: typeof item.status === 'number' ? (bookingStatuses[item.status] ?? 'Unknown') : item.status,
          })),
        );
        this.loading.set(false);
      },
      error: (error: HttpErrorResponse) => {
        this.error.set(this.describeError(error));
        this.loading.set(false);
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
