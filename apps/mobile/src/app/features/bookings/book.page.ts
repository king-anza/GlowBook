import { CurrencyPipe, DatePipe, Location } from '@angular/common';
import { HttpClient, HttpParams, type HttpErrorResponse } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { IonButton, IonCheckbox, IonContent, IonItem, IonTextarea } from '@ionic/angular';

import { environment } from '../../../environments/environment';
import { ExperienceAnalyticsService } from '../../core/analytics/experience-analytics.service';
import { NetworkStatusService } from '../../core/network/network-status.service';
import { FormBehaviorDirective } from '../../core/ui/form-behavior.directive';

interface Slot {
  startUtc: string;
  endUtc: string;
}
interface CalendarDay {
  key: string;
  date: Date;
  available: boolean;
  slotCount: number;
}
interface TimeGroup {
  label: string;
  slots: Slot[];
}
interface BookingOption {
  offeringId: string;
  staffId: string;
  staffName: string;
  earliestStartUtc: string | null;
  basePrice?: number;
  depositAmount?: number;
  estimatedExtras?: string;
  addOns?: { id: string; name: string; price: number }[];
}
interface BookingOptions {
  timeZone: string;
  cancellationPolicy?: string;
  professionals: BookingOption[];
}

@Component({
  selector: 'app-book',
  templateUrl: './book.page.html',
  styleUrls: ['./book.page.scss'],
  imports: [
    DatePipe,
    CurrencyPipe,
    ReactiveFormsModule,
    RouterLink,
    IonContent,
    IonButton,
    IonCheckbox,
    IonItem,
    IonTextarea,
    FormBehaviorDirective,
  ],
})
export class BookPage {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly router = inject(Router);
  private readonly location = inject(Location);
  private readonly fb = inject(FormBuilder);
  private readonly network = inject(NetworkStatusService);
  private readonly analytics = inject(ExperienceAnalyticsService);
  readonly staffId = signal(this.route.snapshot.paramMap.get('staffId')!);
  readonly offeringId = signal(this.route.snapshot.paramMap.get('offeringId')!);
  readonly monthCursor = signal(this.monthStart(this.startOfTomorrow()));
  readonly maximumMonth = this.monthStart(
    new Date(this.startOfTomorrow().getFullYear(), this.startOfTomorrow().getMonth() + 5, 1),
  );

  readonly serviceName = this.route.snapshot.queryParamMap.get('service') ?? 'Beauty appointment';
  readonly staffName = signal(this.route.snapshot.queryParamMap.get('professional') ?? 'Your professional');
  readonly businessName = this.route.snapshot.queryParamMap.get('business') ?? 'Selected studio';
  readonly durationMinutes = Number(this.route.snapshot.queryParamMap.get('duration')) || null;
  readonly price = this.listedPrice(this.route.snapshot.queryParamMap.get('price'));
  readonly viewerTimeZone = Intl.DateTimeFormat().resolvedOptions().timeZone || 'your local time zone';
  readonly salonTimeZone = signal('Africa/Johannesburg');
  readonly cancellationPolicy = signal('Ask the studio about changes or cancellation before booking.');
  readonly rescheduleBookingId = this.route.snapshot.queryParamMap.get('reschedule');
  readonly rescheduleConcurrencyToken = this.route.snapshot.queryParamMap.get('concurrency');

  readonly slots = signal<Slot[]>([]);
  readonly selectedDate = signal<string>('');
  readonly calendarDays = computed<CalendarDay[]>(() => {
    const start = this.rangeStart();
    const length = this.daysInRange(start, this.rangeEnd());
    return Array.from({ length }, (_, offset) => {
      const date = new Date(start);
      date.setDate(date.getDate() + offset);
      const key = this.localDateKey(date);
      const slotCount = this.slots().filter((slot) => this.salonDateKey(slot.startUtc) === key).length;
      return { key, date, available: slotCount > 0, slotCount };
    });
  });
  readonly availableDates = computed(() =>
    this.calendarDays()
      .filter((day) => day.available)
      .map((day) => day.key),
  );
  readonly slotsForSelectedDate = computed(() =>
    this.slots().filter((slot) => this.salonDateKey(slot.startUtc) === this.selectedDate()),
  );
  readonly timeGroups = computed<TimeGroup[]>(() => {
    const slots = this.slotsForSelectedDate();
    return [
      { label: 'Morning', slots: slots.filter((slot) => this.salonHour(slot.startUtc) < 12) },
      {
        label: 'Afternoon',
        slots: slots.filter((slot) => {
          const hour = this.salonHour(slot.startUtc);
          return hour >= 12 && hour < 17;
        }),
      },
      { label: 'Evening', slots: slots.filter((slot) => this.salonHour(slot.startUtc) >= 17) },
    ].filter((group) => group.slots.length > 0);
  });
  readonly error = signal<string | null>(null);
  readonly loading = signal(true);
  readonly selectedSlot = signal<Slot | null>(null);
  readonly submitting = signal(false);
  readonly options = signal<BookingOption[]>([]);
  readonly selectedAddOnIds = signal<string[]>([]);
  readonly currentOption = computed(() => this.options().find((item) =>
    item.offeringId === this.offeringId() && item.staffId === this.staffId()) ?? null);
  readonly baseEstimate = computed(() => this.currentOption()?.basePrice ?? this.price);
  readonly selectedAddOns = computed(() =>
    (this.currentOption()?.addOns ?? []).filter((item) => this.selectedAddOnIds().includes(item.id)));
  readonly addOnEstimateCents = computed(() =>
    this.selectedAddOns().reduce((sum, item) => sum + Math.round(item.price * 100), 0));
  readonly estimatedTotal = computed(() => {
    const base = this.baseEstimate();
    return base === null ? null : (Math.round(base * 100) + this.addOnEstimateCents()) / 100;
  });
  readonly waitlistMessage = signal<string | null>(null);
  readonly notesForm = this.fb.nonNullable.group({ notes: ['', Validators.maxLength(500)] });

  private listedPrice(raw: string | null): number | null {
    if (raw === null || raw.trim() === '') return null;
    const amount = Number(raw);
    return Number.isFinite(amount) && amount >= 0 ? amount : null;
  }

  constructor() {
    this.analytics.record('BookingStarted');
    this.loadOptions();
    this.loadAvailability();
  }

  loadAvailability(): void {
    this.loading.set(true);
    this.error.set(null);
    const from = this.rangeStart();
    const to = this.rangeEnd();
    const params = new HttpParams()
      .set('offeringId', this.offeringId())
      .set('from', this.localDateKey(from))
      .set('to', this.localDateKey(to));
    this.http.get<Slot[]>(`${environment.apiUrl}/api/v1/staff/${this.staffId()}/availability`, { params }).subscribe({
      next: (items) => {
        this.slots.set(items);
        const first = this.calendarDays().find((day) => day.available);
        if (first) this.selectedDate.set(first.key);
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Availability could not be loaded. Check your connection and try again.');
        this.loading.set(false);
      },
    });
  }

  loadOptions(): void {
    const params = new HttpParams().set('from', this.localDateKey(this.startOfTomorrow()));
    this.http
      .get<BookingOptions>(`${environment.apiUrl}/api/v1/offerings/${this.offeringId()}/booking-options`, { params })
      .subscribe({
        next: (value) => {
          this.salonTimeZone.set(value.timeZone);
          if (value.cancellationPolicy) this.cancellationPolicy.set(value.cancellationPolicy);
          this.options.set(value.professionals);
        },
        error: () => undefined,
      });
  }

  moveMonth(direction: number): void {
    const next = new Date(this.monthCursor());
    next.setMonth(next.getMonth() + direction);
    const minimum = this.monthStart(this.startOfTomorrow());
    if (next < minimum || next > this.maximumMonth) return;
    this.monthCursor.set(next);
    this.selectedSlot.set(null);
    this.selectedAddOnIds.set([]);
    this.loadAvailability();
  }

  toggleAddOn(id: string, selected: boolean): void {
    this.selectedAddOnIds.update((items) => (selected ? [...items, id] : items.filter((item) => item !== id)));
  }

  chooseEarliest(): void {
    const current = this.options().find((item) => item.offeringId === this.offeringId());
    if (!current?.earliestStartUtc) {
      this.error.set('No appointment is currently available in the next 90 days.');
      return;
    }
    const key = this.salonDateKey(current.earliestStartUtc);
    const [year, month] = key.split('-').map(Number);
    this.monthCursor.set(new Date(year, month - 1, 1));
    this.selectedDate.set(key);
    this.loadAvailability();
  }

  chooseProfessional(option: BookingOption): void {
    this.staffId.set(option.staffId);
    this.offeringId.set(option.offeringId);
    this.staffName.set(option.staffName);
    if (option.earliestStartUtc) {
      const key = this.salonDateKey(option.earliestStartUtc);
      const [year, month] = key.split('-').map(Number);
      this.monthCursor.set(new Date(year, month - 1, 1));
      this.selectedDate.set(key);
    }
    this.selectedSlot.set(null);
    this.selectedAddOnIds.set([]);
    this.loadAvailability();
  }

  joinWaitlist(): void {
    if (this.submitting()) return;
    this.submitting.set(true);
    this.http
      .post(`${environment.apiUrl}/api/v1/bookings/waitlist`, {
        offeringId: this.offeringId(),
        fromDate: this.localDateKey(this.rangeStart()),
        toDate: this.localDateKey(this.rangeEnd()),
      })
      .subscribe({
        next: () => {
          this.submitting.set(false);
          this.waitlistMessage.set(
            'You are on the waitlist for this date range. Glow will notify you in first-joined order if a matching time opens; the time will not be held.',
          );
        },
        error: () => {
          this.submitting.set(false);
          this.error.set('You may already be on this waitlist, or the date range is no longer eligible.');
        },
      });
  }

  chooseDate(day: CalendarDay): void {
    if (day.available) {
      this.selectedDate.set(day.key);
      this.selectedSlot.set(null);
    }
  }
  chooseSlot(slot: Slot): void {
    this.selectedSlot.set(slot);
    this.error.set(null);
  }
  book(slot: Slot): void {
    if (this.submitting() || this.notesForm.invalid) return;
    if (!this.network.online()) {
      this.error.set('Reconnect before requesting this appointment. Nothing was queued or submitted.');
      return;
    }
    this.error.set(null);
    this.submitting.set(true);
    const notes = this.notesForm.controls.notes.value.trim();
    const url = this.rescheduleBookingId
      ? `${environment.apiUrl}/api/v1/bookings/${this.rescheduleBookingId}/reschedule`
      : `${environment.apiUrl}/api/v1/bookings`;
    const body = this.rescheduleBookingId
      ? { startUtc: slot.startUtc, concurrencyToken: this.rescheduleConcurrencyToken }
      : {
          offeringId: this.offeringId(),
          startUtc: slot.startUtc,
          idempotencyKey: crypto.randomUUID(),
          notes: notes || null,
          addOnIds: this.selectedAddOnIds(),
        };
    this.http.post(url, body).subscribe({
      next: () => {
        this.analytics.record('BookingCompleted');
        this.selectedSlot.set(null);
        this.submitting.set(false);
        void this.router.navigateByUrl(this.rescheduleBookingId ? '/bookings?rescheduled=true' : '/bookings');
      },
      error: (error: HttpErrorResponse) => {
        this.submitting.set(false);
        if (error.status === 0) {
          this.error.set(
            'The connection dropped before the request completed. Your selection and notes are preserved; check My bookings before trying again.',
          );
          return;
        }
        if (error.status === 401) {
          this.error.set('Sign in again before requesting your appointment.');
          return;
        }
        if (error.status === 403) {
          this.error.set('This account cannot request appointments. Check your account permissions.');
          return;
        }
        if (error.status !== 409) {
          this.error.set('Your appointment could not be requested. Please try again.');
          return;
        }
        this.error.set('That time is no longer available or the service is not bookable. Choose another time.');
        this.selectedSlot.set(null);
        this.loadAvailability();
      },
    });
  }
  goBack(): void {
    const navigationId = typeof window === 'undefined' ? 0 : Number(window.history.state?.navigationId ?? 0);
    if (navigationId > 1) this.location.back();
    else void this.router.navigateByUrl('/home');
  }
  slotDuration(slot: Slot): number {
    return Math.round((new Date(slot.endUtc).getTime() - new Date(slot.startUtc).getTime()) / 60_000);
  }
  private startOfTomorrow(): Date {
    const date = new Date();
    date.setHours(0, 0, 0, 0);
    date.setDate(date.getDate() + 1);
    return date;
  }
  private rangeStart(): Date {
    const cursor = new Date(this.monthCursor());
    const tomorrow = this.startOfTomorrow();
    return cursor.getFullYear() === tomorrow.getFullYear() && cursor.getMonth() === tomorrow.getMonth()
      ? tomorrow
      : cursor;
  }
  private rangeEnd(): Date {
    const cursor = this.monthCursor();
    return new Date(cursor.getFullYear(), cursor.getMonth() + 1, 0);
  }
  private monthStart(date: Date): Date {
    return new Date(date.getFullYear(), date.getMonth(), 1);
  }
  private daysInRange(from: Date, to: Date): number {
    return Math.floor((to.getTime() - from.getTime()) / 86_400_000) + 1;
  }
  private salonDateKey(value: string): string {
    const parts = new Intl.DateTimeFormat('en-CA', {
      timeZone: this.salonTimeZone(),
      year: 'numeric',
      month: '2-digit',
      day: '2-digit',
    }).formatToParts(new Date(value));
    const find = (type: string) => parts.find((part) => part.type === type)?.value ?? '';
    return `${find('year')}-${find('month')}-${find('day')}`;
  }
  private salonHour(value: string): number {
    return Number(
      new Intl.DateTimeFormat('en-ZA', { timeZone: this.salonTimeZone(), hour: '2-digit', hourCycle: 'h23' }).format(
        new Date(value),
      ),
    );
  }
  private localDateKey(date: Date): string {
    const year = date.getFullYear();
    const month = String(date.getMonth() + 1).padStart(2, '0');
    const day = String(date.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
  }
}
