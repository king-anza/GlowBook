import { DatePipe } from '@angular/common';
import { HttpClient, type HttpErrorResponse } from '@angular/common/http';
import { Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormsModule } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { IonButton, IonContent, IonInput, IonSelect, IonSelectOption, IonTextarea } from '@ionic/angular';

import { finalize, Subscription, timeout, TimeoutError } from 'rxjs';

import { environment } from '../../../environments/environment';
import { NetworkStatusService } from '../../core/network/network-status.service';
import { ConfirmationService } from '../../core/ui/confirmation.service';
import { EmptyStateComponent } from '../../core/ui/empty-state.component';
import { FeedbackBannerComponent } from '../../core/ui/feedback-banner.component';

interface Booking {
  id: string;
  businessName: string;
  serviceName: string;
  staffName: string;
  startUtc: string;
  status: string;
  concurrencyToken: string;
  staffMemberId: string;
  offeringId: string;
  price: number;
  durationMinutes: number;
  timeZone: string;
  cancellationPolicy: string;
  addOns?: string[];
  addOnsTotal?: number;
  estimatedTotal?: number;
  depositAmount?: number;
  estimatedExtras?: string;
  timeline?: { type: string; label: string; occurredAtUtc: string; detail: string | null; isCurrent: boolean }[];
}
interface WaitlistEntry {
  id: string;
  offeringId: string;
  businessName: string;
  serviceName: string;
  staffName: string;
  fromDate: string;
  toDate: string;
  expiresAtUtc: string;
  status: string;
  offeredStartUtc: string | null;
}
interface Review {
  id: string;
  bookingId: string;
  rating: number;
  comment: string | null;
  concurrencyToken: string;
  breakdown?: ReviewBreakdown;
  wouldBookAgain?: boolean | null;
}
interface ReviewBreakdown {
  result: number | null;
  professionalism: number | null;
  punctuality: number | null;
  cleanliness: number | null;
  value: number | null;
  communication: number | null;
  photoAccuracy: number | null;
}
interface PostBookingSurvey {
  bookingId: string;
  variant: 1 | 2;
  submitted: boolean;
  discoverySource: string | null;
  priceExperience: string | null;
  providerChoiceReason: string | null;
  bookingHesitation: string | null;
  nextDesiredService: string | null;
  submittedAtUtc: string | null;
}
type ReviewDimension = keyof ReviewBreakdown;

@Component({
  selector: 'app-bookings',
  templateUrl: './bookings.page.html',
  imports: [
    DatePipe,
    FormsModule,
    RouterLink,
    IonContent,
    IonButton,
    IonInput,
    IonSelect,
    IonSelectOption,
    IonTextarea,
    EmptyStateComponent,
    FeedbackBannerComponent,
  ],
})
export class BookingsPage {
  private readonly destroyRef = inject(DestroyRef);
  private bookingRequest?: Subscription;
  private readonly http = inject(HttpClient);
  private readonly confirmation = inject(ConfirmationService);
  private readonly route = inject(ActivatedRoute);
  private readonly network = inject(NetworkStatusService);
  readonly highlightedId = this.route.snapshot.queryParamMap.get('booking');
  readonly bookings = signal<Booking[]>([]);
  readonly waitlist = signal<WaitlistEntry[]>([]);
  readonly loading = signal(true);
  readonly reviews = signal<Review[]>([]);
  readonly surveys = signal<PostBookingSurvey[]>([]);
  readonly message = signal<string | null>(null);
  readonly error = signal<string | null>(null);
  readonly busyId = signal<string | null>(null);
  readonly reviewRatings: Partial<Record<string, number>> = {};
  readonly reviewComments: Partial<Record<string, string>> = {};
  readonly reviewDimensionRatings: Record<string, Partial<ReviewBreakdown>> = {};
  readonly reviewRecommendations: Record<string, boolean | null> = {};
  readonly surveyDiscoverySources: Partial<Record<string, string>> = {};
  readonly surveyPriceExperiences: Partial<Record<string, string>> = {};
  readonly surveyProviderReasons: Partial<Record<string, string>> = {};
  readonly surveyHesitations: Partial<Record<string, string>> = {};
  readonly surveyNextServices: Partial<Record<string, string>> = {};
  readonly reviewDimensions: { key: ReviewDimension; label: string; optional?: boolean }[] = [
    { key: 'result', label: 'Result' },
    { key: 'professionalism', label: 'Professionalism' },
    { key: 'punctuality', label: 'Punctuality' },
    { key: 'cleanliness', label: 'Cleanliness' },
    { key: 'value', label: 'Value' },
    { key: 'communication', label: 'Communication' },
    { key: 'photoAccuracy', label: 'Photo accuracy', optional: true },
  ];
  constructor() {
    if (this.route.snapshot.queryParamMap.get('rescheduled') === 'true')
      this.message.set('Your new time was requested and awaits confirmation.');
    this.load();
  }
  async cancel(booking: Booking): Promise<void> {
    if (
      !(await this.confirmation.confirm(
        'Cancel this booking?',
        'Your appointment will be released and may be booked by someone else.',
        'Cancel booking',
      ))
    )
      return;
    this.message.set(null);
    this.error.set(null);
    if (!this.startAction(booking.id)) return;
    this.http
      .post(`${environment.apiUrl}/api/v1/bookings/${booking.id}/cancel`, {
        reason: null,
        concurrencyToken: booking.concurrencyToken,
      })
      .subscribe({
        next: () => {
          this.message.set('Booking cancelled.');
          this.busyId.set(null);
          this.load();
        },
        error: () => {
          this.error.set('The booking changed. Refresh and try again.');
          this.busyId.set(null);
        },
      });
  }
  review(booking: Booking): void {
    if (!this.startAction(booking.id)) return;
    this.http
      .post(`${environment.apiUrl}/api/v1/bookings/${booking.id}/review`, {
        rating: this.reviewRatings[booking.id] ?? 5,
        comment: this.reviewComments[booking.id] || null,
        ...this.reviewBreakdownRequest(booking.id),
        wouldBookAgain: this.reviewRecommendations[booking.id] ?? null,
      })
      .subscribe({
        next: () => {
          this.message.set('Thank you for your review.');
          this.busyId.set(null);
          this.loadReviews();
        },
        error: () => {
          this.error.set('This booking cannot be reviewed. Your comment is preserved.');
          this.busyId.set(null);
        },
      });
  }
  reviewFor(bookingId: string): Review | undefined {
    return this.reviews().find((item) => item.bookingId === bookingId);
  }
  updateReview(review: Review): void {
    if (!this.startAction(review.id)) return;
    this.http
      .patch<Review>(`${environment.apiUrl}/api/v1/reviews/${review.id}`, {
        rating: this.reviewRatings[review.id] ?? review.rating,
        comment: this.reviewComments[review.id] ?? review.comment,
        concurrencyToken: review.concurrencyToken,
        ...this.reviewBreakdownRequest(review.id, review.breakdown),
        wouldBookAgain: this.reviewRecommendations[review.id] ?? review.wouldBookAgain ?? null,
      })
      .subscribe({
        next: () => {
          this.message.set('Review updated.');
          this.busyId.set(null);
          this.loadReviews();
        },
        error: () => {
          this.error.set('The review changed. Your edits are preserved; refresh and try again.');
          this.busyId.set(null);
        },
      });
  }
  async deleteReview(review: Review): Promise<void> {
    if (
      !(await this.confirmation.confirm(
        'Remove your review?',
        'This review will no longer appear on the business profile.',
        'Remove review',
      ))
    )
      return;
    if (!this.startAction(review.id)) return;
    this.http.delete(`${environment.apiUrl}/api/v1/reviews/${review.id}`).subscribe({
      next: () => {
        this.message.set('Review removed.');
        this.busyId.set(null);
        this.loadReviews();
      },
      error: () => {
        this.error.set('The review could not be removed.');
        this.busyId.set(null);
      },
    });
  }
  load(): void {
    this.bookingRequest?.unsubscribe();
    this.loading.set(true);
    this.error.set(null);
    this.bookingRequest = this.http.get<(Omit<Booking, 'status'> & { status: string | number })[]>(
      `${environment.apiUrl}/api/v1/bookings`,
    ).pipe(
      timeout({ first: 15_000 }),
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.loading.set(false)),
    ).subscribe({
      next: (items) => {
        if (!Array.isArray(items)) {
          this.error.set('The booking service returned an unexpected response. Please try again.');
          return;
        }
        const statuses = ['Pending', 'Confirmed', 'Rejected', 'Cancelled', 'Completed', 'NoShow'];
        this.bookings.set(items.map((item) => ({
          ...item,
          status: typeof item.status === 'number' ? (statuses[item.status] ?? 'Unknown') : item.status,
        })));
      },
      error: (error: HttpErrorResponse | TimeoutError) => {
        if (error instanceof TimeoutError) {
          this.error.set('Your bookings took too long to load. Please try again.');
          return;
        }
        if (error.status === 401 || error.status === 403) this.bookings.set([]);
        this.error.set(error.status === 403
          ? 'This account cannot access customer bookings. For studio appointments, open Studio bookings.'
          : error.status === 401 ? 'Sign in again to view your bookings.' : 'Your bookings could not be loaded. Please try again.');
      },
    });
    this.http.get<WaitlistEntry[]>(`${environment.apiUrl}/api/v1/bookings/waitlist`).subscribe({
      next: (items) => this.waitlist.set(items),
      error: () => undefined,
    });
    this.loadReviews();
    this.loadSurveys();
  }
  cancelWaitlist(item: WaitlistEntry): void {
    if (!this.startAction(item.id)) return;
    this.http.delete(`${environment.apiUrl}/api/v1/bookings/waitlist/${item.id}`).subscribe({
      next: () => {
        this.busyId.set(null);
        this.message.set('Waitlist request removed.');
        this.load();
      },
      error: () => {
        this.busyId.set(null);
        this.error.set('The waitlist request could not be removed.');
      },
    });
  }
  canReschedule(booking: Booking): boolean {
    return (
      ['Pending', 'Confirmed'].includes(booking.status) &&
      new Date(booking.startUtc).getTime() > Date.now() + 86_400_000
    );
  }
  exportCalendar(booking: Booking): void {
    this.http
      .get(`${environment.apiUrl}/api/v1/bookings/${booking.id}/calendar.ics`, { responseType: 'blob' })
      .subscribe({
        next: (blob) => {
          const url = URL.createObjectURL(blob);
          const link = document.createElement('a');
          link.href = url;
          link.download = `glow-${booking.id}.ics`;
          link.click();
          URL.revokeObjectURL(url);
          this.message.set('Calendar event downloaded for Google, Apple or another calendar app.');
        },
        error: () => this.error.set('The calendar event could not be downloaded.'),
      });
  }
  reviewDimensionValue(id: string, dimension: ReviewDimension, existing?: ReviewBreakdown): number | null {
    return (
      this.reviewDimensionRatings[id]?.[dimension] ??
      existing?.[dimension] ??
      (dimension === 'photoAccuracy' ? null : 5)
    );
  }
  setReviewDimension(id: string, dimension: ReviewDimension, value: number | null): void {
    this.reviewDimensionRatings[id] = { ...this.reviewDimensionRatings[id], [dimension]: value };
  }
  surveyFor(bookingId: string): PostBookingSurvey | undefined {
    return this.surveys().find((item) => item.bookingId === bookingId);
  }
  submitSurvey(survey: PostBookingSurvey): void {
    const actionId = `survey-${survey.bookingId}`;
    if (!this.startAction(actionId)) return;
    const body = {
      variant: survey.variant,
      discoverySource: survey.variant === 1 ? this.surveyDiscoverySources[survey.bookingId] || null : null,
      priceExperience: survey.variant === 2 ? this.surveyPriceExperiences[survey.bookingId] || null : null,
      providerChoiceReason: survey.variant === 1 ? this.surveyProviderReasons[survey.bookingId] || null : null,
      bookingHesitation: survey.variant === 2 ? this.surveyHesitations[survey.bookingId] || null : null,
      nextDesiredService: this.surveyNextServices[survey.bookingId]?.trim() || null,
    };
    if (
      !body.nextDesiredService ||
      (survey.variant === 1 && (!body.discoverySource || !body.providerChoiceReason)) ||
      (survey.variant === 2 && (!body.priceExperience || !body.bookingHesitation))
    ) {
      this.busyId.set(null);
      this.error.set('Answer all three short survey questions before sending.');
      return;
    }
    this.http
      .post<PostBookingSurvey>(`${environment.apiUrl}/api/v1/bookings/${survey.bookingId}/survey`, body)
      .subscribe({
        next: (submitted) => {
          this.surveys.update((items) =>
            items.map((item) => (item.bookingId === submitted.bookingId ? submitted : item)),
          );
          this.busyId.set(null);
          this.message.set('Thank you. Your short survey was recorded.');
        },
        error: () => {
          this.busyId.set(null);
          this.error.set('The survey could not be sent. Your answers are preserved.');
        },
      });
  }
  private reviewBreakdownRequest(id: string, existing?: ReviewBreakdown): Record<string, number | null> {
    const value = (key: ReviewDimension) => this.reviewDimensionValue(id, key, existing);
    return {
      resultRating: value('result'),
      professionalismRating: value('professionalism'),
      punctualityRating: value('punctuality'),
      cleanlinessRating: value('cleanliness'),
      valueRating: value('value'),
      communicationRating: value('communication'),
      photoAccuracyRating: value('photoAccuracy'),
    };
  }
  private loadReviews(): void {
    this.http.get<Review[]>(`${environment.apiUrl}/api/v1/reviews`).subscribe({
      next: (items) => {
        this.reviews.set(items);
        for (const item of items) {
          this.reviewRatings[item.id] = item.rating;
          this.reviewComments[item.id] = item.comment ?? '';
          this.reviewRecommendations[item.id] = item.wouldBookAgain ?? null;
        }
      },
      error: () => undefined,
    });
  }
  private loadSurveys(): void {
    this.http.get<PostBookingSurvey[]>(`${environment.apiUrl}/api/v1/bookings/surveys`).subscribe({
      next: (items) => this.surveys.set(items),
      error: () => undefined,
    });
  }
  private startAction(id: string): boolean {
    if (this.busyId()) return false;
    if (!this.network.online()) {
      this.error.set('Reconnect before making this change. It was not queued or submitted.');
      return false;
    }
    this.busyId.set(id);
    this.error.set(null);
    return true;
  }
}
