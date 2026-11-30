import { DecimalPipe } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { IonButton, IonCard, IonCardContent, IonCardHeader, IonCardTitle, IonContent, IonIcon } from '@ionic/angular';

import { environment } from '../../../environments/environment';
import { AuthService } from '../../core/auth/auth.service';
import { ConfirmationService } from '../../core/ui/confirmation.service';
import { EmptyStateComponent } from '../../core/ui/empty-state.component';
import { FeedbackBannerComponent } from '../../core/ui/feedback-banner.component';

interface Offering {
  id: string;
  staffId: string;
  staffName: string;
  price: number;
  durationMinutes: number;
}
interface Service {
  id: string;
  category: string;
  name: string;
  description: string;
  offerings: Offering[];
}
interface Business {
  isDemo: boolean;
  tradingName: string;
  description: string;
  cancellationPolicy: string;
  publicEmail: string | null;
  publicPhone: string | null;
  addressLine1: string;
  addressLine2: string | null;
  suburb: string;
  city: string;
  province: string;
  postalCode: string;
  services: Service[];
  portfolioImages: { id: string; imageUrl: string; altText: string }[];
  staff: { id: string; displayName: string; biography: string }[];
  openingHours: { day: string; opensAt: string; closesAt: string }[];
}
interface Reviews {
  averageRating: number;
  reviewCount: number;
  reviews: { id: string; rating: number; comment: string | null }[];
}

@Component({
  selector: 'app-business-detail',
  templateUrl: './business-detail.page.html',
  imports: [
    DecimalPipe,
    RouterLink,
    IonButton,
    IonContent,
    IonIcon,
    IonCard,
    IonCardHeader,
    IonCardTitle,
    IonCardContent,
    EmptyStateComponent,
    FeedbackBannerComponent,
  ],
})
export class BusinessDetailPage {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly auth = inject(AuthService);
  private readonly confirmation = inject(ConfirmationService);
  readonly businessId = this.route.snapshot.paramMap.get('id')!;
  readonly business = signal<Business | null>(null);
  readonly reviews = signal<Reviews | null>(null);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);
  readonly reviewsError = signal(false);
  readonly blocked = signal(false);
  readonly safetyMessage = signal<string | null>(null);
  readonly isAuthenticated = this.auth.isAuthenticated;
  readonly reviewPage = signal(1);
  readonly reviewPageSize = 20;
  readonly primaryOffering = computed(
    () => this.business()?.services.flatMap((service) => service.offerings)[0] ?? null,
  );
  readonly primaryService = computed(() => {
    const offering = this.primaryOffering();
    return offering
      ? (this.business()?.services.find((service) => service.offerings.some((item) => item.id === offering.id)) ?? null)
      : null;
  });
  constructor() {
    this.loadBusiness();
    this.loadReviews();
    if (this.auth.isAuthenticated()) {
      this.http
        .put(`${environment.apiUrl}/api/v1/discovery/recent/${this.businessId}`, {})
        .subscribe({ error: () => undefined });
      this.http.get<string[]>(`${environment.apiUrl}/api/v1/safety/blocks/businesses`).subscribe({
        next: (items) => this.blocked.set(items.includes(this.businessId)),
        error: () => undefined,
      });
    }
  }

  async toggleBlock(): Promise<void> {
    const willBlock = !this.blocked();
    if (
      willBlock &&
      !(await this.confirmation.confirm(
        'Block this business?',
        'It will be hidden from your discovery results. You can unblock it in the Safety centre.',
        'Block business',
      ))
    )
      return;
    const request = willBlock
      ? this.http.put(`${environment.apiUrl}/api/v1/safety/blocks/businesses/${this.businessId}`, {})
      : this.http.delete(`${environment.apiUrl}/api/v1/safety/blocks/businesses/${this.businessId}`);
    request.subscribe({
      next: () => {
        this.blocked.set(willBlock);
        this.safetyMessage.set(willBlock ? 'This business is now blocked.' : 'This business was unblocked.');
      },
      error: () => this.safetyMessage.set('The block setting could not be changed.'),
    });
  }
  loadBusiness(): void {
    this.loading.set(true);
    this.error.set(null);
    this.http.get<Business>(`${environment.apiUrl}/api/v1/businesses/${this.businessId}`).subscribe({
      next: (value) => {
        this.business.set(value);
        this.loading.set(false);
      },
      error: () => {
        this.error.set('This business could not be loaded. It may no longer be available.');
        this.loading.set(false);
      },
    });
  }
  loadReviews(page = 1): void {
    this.reviewsError.set(false);
    const params = new HttpParams().set('page', page).set('pageSize', this.reviewPageSize);
    this.http.get<Reviews>(`${environment.apiUrl}/api/v1/businesses/${this.businessId}/reviews`, { params }).subscribe({
      next: (value) => {
        this.reviews.set(value);
        this.reviewPage.set(page);
      },
      error: () => this.reviewsError.set(true),
    });
  }
  previousReviewPage(): void {
    if (this.reviewPage() > 1) this.loadReviews(this.reviewPage() - 1);
  }
  nextReviewPage(): void {
    if (this.reviewPage() * this.reviewPageSize < (this.reviews()?.reviewCount ?? 0))
      this.loadReviews(this.reviewPage() + 1);
  }

  directionsUrl(item: Business): string {
    const address = [item.addressLine1, item.addressLine2, item.suburb, item.city, item.province, item.postalCode]
      .filter(Boolean)
      .join(', ');
    return `https://www.google.com/maps/search/?api=1&query=${encodeURIComponent(address)}`;
  }
}
