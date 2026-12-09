import { DatePipe, DecimalPipe, KeyValuePipe } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { IonButton, IonCard, IonCardContent, IonCardHeader, IonCardTitle, IonContent, IonIcon } from '@ionic/angular';

import { environment } from '../../../environments/environment';
import { ExperienceAnalyticsService } from '../../core/analytics/experience-analytics.service';
import { AuthService } from '../../core/auth/auth.service';
import { ConfirmationService } from '../../core/ui/confirmation.service';
import { EmptyStateComponent } from '../../core/ui/empty-state.component';
import { FeedbackBannerComponent } from '../../core/ui/feedback-banner.component';
import { PortfolioImageDirective } from '../../core/ui/portfolio-image.directive';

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
  portfolioImages: PortfolioImage[];
  staff: {
    id: string;
    displayName: string;
    biography: string;
    specialities?: string[];
    nextAvailableAtUtc: string | null;
    verificationLabel: string;
    portfolioImages?: PortfolioImage[];
  }[];
  openingHours: { day: string; opensAt: string; closesAt: string }[];
  trust?: {
    businessApproved: boolean;
    ownerEmailVerified: boolean;
    isDemo: boolean;
    approvedAtUtc: string | null;
    explanation: string;
  };
}
interface PortfolioImage {
  id: string;
  imageUrl: string;
  altText: string;
  staffMemberId: string | null;
  tags?: string[];
}
interface Reviews {
  averageRating: number;
  reviewCount: number;
  reviews: {
    id: string;
    rating: number;
    comment: string | null;
    breakdown?: Record<string, number | null>;
    wouldBookAgain?: boolean | null;
  }[];
}

@Component({
  selector: 'app-business-detail',
  templateUrl: './business-detail.page.html',
  imports: [
    PortfolioImageDirective,
    DecimalPipe,
    DatePipe,
    KeyValuePipe,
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
  private galleryPointerX: number | null = null;
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly auth = inject(AuthService);
  private readonly confirmation = inject(ConfirmationService);
  private readonly analytics = inject(ExperienceAnalyticsService);
  readonly businessId = this.route.snapshot.paramMap.get('id')!;
  readonly business = signal<Business | null>(null);
  readonly reviews = signal<Reviews | null>(null);
  readonly loading = signal(true);
  readonly error = signal<string | null>(null);
  readonly reviewsError = signal(false);
  readonly blocked = signal(false);
  readonly safetyMessage = signal<string | null>(null);
  readonly saved = signal(false);
  readonly shareMessage = signal<string | null>(null);
  readonly activeImageIndex = signal(0);
  readonly galleryOpen = signal(false);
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

  reviewDimensionLabel(key: string): string {
    const labels: Record<string, string> = {
      result: 'Result',
      professionalism: 'Professionalism',
      punctuality: 'Punctuality',
      cleanliness: 'Cleanliness',
      value: 'Value',
      communication: 'Communication',
      photoAccuracy: 'Photo accuracy',
    };
    return labels[key] ?? key;
  }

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
      this.http.get<string[]>(`${environment.apiUrl}/api/v1/discovery/saved`).subscribe({
        next: (items) => this.saved.set(items.includes(this.businessId)),
        error: () => undefined,
      });
    }
  }

  activeImage(item: Business): PortfolioImage | null {
    return item.portfolioImages[this.activeImageIndex()] ?? item.portfolioImages[0] ?? null;
  }

  selectImage(index: number): void {
    this.activeImageIndex.set(index);
  }

  moveImage(item: Business, direction: number): void {
    if (!item.portfolioImages.length) return;
    this.activeImageIndex.update(
      (index) => (index + direction + item.portfolioImages.length) % item.portfolioImages.length,
    );
  }

  startGallerySwipe(event: PointerEvent): void {
    this.galleryPointerX = event.clientX;
  }

  finishGallerySwipe(item: Business, event: PointerEvent): void {
    if (this.galleryPointerX === null) return;
    const distance = event.clientX - this.galleryPointerX;
    this.galleryPointerX = null;
    if (Math.abs(distance) >= 40) this.moveImage(item, distance < 0 ? 1 : -1);
  }

  toggleSaved(): void {
    const request = this.saved()
      ? this.http.delete(`${environment.apiUrl}/api/v1/discovery/saved/${this.businessId}`)
      : this.http.put(`${environment.apiUrl}/api/v1/discovery/saved/${this.businessId}`, {});
    request.subscribe({
      next: () => this.saved.update((value) => !value),
      error: () => this.shareMessage.set('The saved setting could not be changed.'),
    });
  }

  async shareBusiness(item: Business): Promise<void> {
    await this.share(
      item.tradingName,
      `Discover ${item.tradingName} on Glow.`,
      `${location.origin}/businesses/${this.businessId}`,
    );
    this.analytics.record('BusinessShared');
  }

  async shareService(item: Business, service: Service): Promise<void> {
    await this.share(
      `${service.name} at ${item.tradingName}`,
      `${service.name} by ${item.tradingName} on Glow.`,
      `${location.origin}/businesses/${this.businessId}#service-${service.id}`,
    );
    this.analytics.record('ServiceShared');
  }

  private async share(title: string, text: string, url: string): Promise<void> {
    try {
      if (navigator.share) await navigator.share({ title, text, url });
      else {
        await navigator.clipboard.writeText(url);
        this.shareMessage.set('Link copied.');
      }
    } catch {
      // Closing the native share sheet is not an error the customer needs to resolve.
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
        this.activeImageIndex.set(0);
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
