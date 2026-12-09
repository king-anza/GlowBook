import { DatePipe } from '@angular/common';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  IonButton,
  IonContent,
  IonHeader,
  IonInput,
  IonItem,
  IonSelect,
  IonSelectOption,
  IonTextarea,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';

import { environment } from '../../../environments/environment';
import { ConfirmationService } from '../../core/ui/confirmation.service';
import { PortfolioImageDirective } from '../../core/ui/portfolio-image.directive';

interface Business {
  id: string;
  tradingName: string;
  description: string;
  isDemo: boolean;
  status: string;
  location: { suburb: string; city: string; province: string };
  staff: { id: string }[];
}

interface AdminUser {
  id: string;
  email: string;
  displayName: string;
  accountStatus: string;
  createdAtUtc: string;
}

interface Booking {
  id: string;
  businessName: string;
  serviceName: string;
  staffName: string;
  startUtc: string;
  status: string;
}

interface AuditLog {
  id: string;
  action: string;
  subjectType: string;
  subjectId: string;
  details: string | null;
  occurredAtUtc: string;
}

interface ModerationReview {
  id: string;
  businessName: string;
  rating: number;
  comment: string | null;
  status: string;
  createdAtUtc: string;
}

interface ModerationImage {
  id: string;
  businessName: string;
  imageUrl: string;
  altText: string;
  status: string;
  consentConfirmed: boolean;
  createdAtUtc: string;
}
interface SpaceReport {
  id: string;
  opportunityTitle: string;
  businessName: string;
  reason: string;
  details: string;
  createdAtUtc: string;
}
interface SafetyCase {
  id: string;
  subjectType: string;
  subjectId: string;
  subjectLabel: string;
  category: string;
  status: string;
  priority: string;
  resolution: string;
  details: string;
  decisionReason: string | null;
  createdAtUtc: string;
}
interface ExperienceAnalytics {
  periodDays: number;
  searches: number;
  successfulSearches: number;
  searchSuccessPercent: number;
  searchAbandonments: number;
  bookingStarts: number;
  bookingCompletions: number;
  bookingConversionPercent: number;
  repeatCustomers: number;
  onboardingCompletions: number;
  retentionDays: number;
}
interface FeaturedPlacement {
  id: string;
  targetType: 'Business' | 'WorkspaceOpportunity';
  targetId: string;
  targetName: string;
  label: string;
  startsAtUtc: string;
  endsAtUtc: string;
  priority: number;
  previewMonthlyPrice: number;
  status: 'Active' | 'Paused';
  isCurrentlyFeatured: boolean;
}
interface CommercialInsights {
  planInterest: Record<string, number>;
  conceptInterest: Record<string, number>;
  featuredImpressions: number;
  featuredClicks: number;
  featuredClickThroughPercent: number;
  analyticsPeriodDays: number;
}
interface SpaceTarget {
  id: string;
  title: string;
}
interface CuratedCollection {
  id: string;
  title: string;
  description: string;
  slug: string;
  startsAtUtc: string;
  endsAtUtc: string;
  isActive: boolean;
  businessIds: string[];
}
interface ProductFeedback {
  id: string;
  kind: 'Suggestion' | 'SearchGap' | 'ProviderSuggestion' | 'ProviderTrend';
  category: string;
  status: 'Received' | 'Researching' | 'Planned' | 'Building' | 'Released' | 'NotPlanned';
  isAnonymous: boolean;
  details: string;
  searchTerm: string | null;
  city: string | null;
  minimumPrice: number | null;
  maximumPrice: number | null;
  reporterDisplayName: string | null;
  businessName?: string | null;
  adminNote: string | null;
  isPublic: boolean;
  publicTitle: string | null;
  publicSummary: string | null;
  voteCount: number;
  createdAtUtc: string;
}
interface InsightBreakdown {
  label: string;
  count: number;
}
interface CustomerInsights {
  periodDays: number;
  averageRating: number;
  ratingCount: number;
  suggestions: number;
  unsuccessfulSearches: number;
  saves: number;
  searchAbandonments: number;
  cancellations: number;
  repeatCustomers: number;
  ratingDimensions: InsightBreakdown[];
  suggestionCategories: InsightBreakdown[];
  regions: InsightBreakdown[];
  seasonalPatterns: InsightBreakdown[];
}
interface InsightBacklogItem {
  id: string;
  sourceFeedbackId: string | null;
  title: string;
  evidence: string;
  frequency: number;
  affectedSegment: string;
  businessValue: string;
  effort: string;
  privacySafetyAssessment: string;
  createdAtUtc: string;
}

@Component({
  selector: 'app-admin',
  templateUrl: './admin.page.html',
  styleUrls: ['./admin.page.scss'],
  imports: [
    PortfolioImageDirective,
    DatePipe,
    FormsModule,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonContent,
    IonButton,
    IonItem,
    IonInput,
    IonSelect,
    IonSelectOption,
    IonTextarea,
  ],
})
export class AdminPage {
  private readonly http = inject(HttpClient);
  private readonly confirmation = inject(ConfirmationService);
  readonly pendingBusinesses = signal<Business[]>([]);
  readonly managedBusinesses = signal<Business[]>([]);
  readonly users = signal<AdminUser[]>([]);
  readonly bookings = signal<Booking[]>([]);
  readonly audits = signal<AuditLog[]>([]);
  readonly reviews = signal<ModerationReview[]>([]);
  readonly portfolioImages = signal<ModerationImage[]>([]);
  readonly spaceReports = signal<SpaceReport[]>([]);
  readonly safetyCases = signal<SafetyCase[]>([]);
  readonly analytics = signal<ExperienceAnalytics | null>(null);
  readonly placements = signal<FeaturedPlacement[]>([]);
  readonly commercialInsights = signal<CommercialInsights | null>(null);
  readonly spaceTargets = signal<SpaceTarget[]>([]);
  readonly curatedCollections = signal<CuratedCollection[]>([]);
  readonly productFeedback = signal<ProductFeedback[]>([]);
  readonly customerInsights = signal<CustomerInsights | null>(null);
  readonly insightBacklog = signal<InsightBacklogItem[]>([]);
  readonly entityHistory = signal<AuditLog[]>([]);
  readonly historyTitle = signal<string | null>(null);
  readonly search = signal('');
  readonly caseStatus = signal('Open');
  readonly busyId = signal<string | null>(null);
  readonly message = signal<string | null>(null);
  readonly loading = signal(true);
  readonly userPage = signal(1);
  readonly auditPage = signal(1);
  readonly pageSize = 20;
  readonly rejectionReasons: Record<string, string> = {};
  readonly decisionReasons: Record<string, string> = {};
  readonly feedbackNotes: Record<string, string> = {};
  readonly feedbackPublicTitles: Record<string, string> = {};
  readonly feedbackPublicSummaries: Record<string, string> = {};
  insightSourceFeedbackId = '';
  insightTitle = '';
  insightEvidence = '';
  insightFrequency = 1;
  insightAffectedSegment = '';
  insightBusinessValue = '';
  insightEffort = 'Unknown';
  insightPrivacySafetyAssessment = '';
  placementTargetType: 'Business' | 'WorkspaceOpportunity' = 'Business';
  placementTargetId = '';
  placementLabel = 'Featured preview';
  placementStartsAt = '';
  placementEndsAt = '';
  placementPriority = 5;
  placementPreviewPrice = 149;
  collectionTitle = '';
  collectionDescription = '';
  collectionStartsAt = '';
  collectionEndsAt = '';
  collectionBusinessIds: string[] = [];
  readonly filteredSafetyCases = computed(() => {
    const term = this.search().trim().toLowerCase();
    const status = this.caseStatus();
    return this.safetyCases().filter(
      (item) =>
        (status === 'All' ||
          (status === 'Open' ? ['Submitted', 'UnderReview'].includes(item.status) : item.status === status)) &&
        (!term ||
          `${item.subjectLabel} ${item.subjectType} ${item.category} ${item.details}`.toLowerCase().includes(term)),
    );
  });
  readonly filteredPendingBusinesses = computed(() => {
    const term = this.search().trim().toLowerCase();
    return this.pendingBusinesses().filter(
      (item) =>
        !term ||
        `${item.tradingName} ${item.location.city} ${item.location.suburb} ${item.status}`.toLowerCase().includes(term),
    );
  });
  readonly filteredManagedBusinesses = computed(() => {
    const term = this.search().trim().toLowerCase();
    return this.managedBusinesses().filter(
      (item) =>
        !term ||
        `${item.tradingName} ${item.location.city} ${item.location.suburb} ${item.status}`.toLowerCase().includes(term),
    );
  });
  readonly filteredUsers = computed(() =>
    this.filter(this.users(), (item) => `${item.displayName} ${item.email} ${item.accountStatus}`),
  );
  readonly filteredBookings = computed(() =>
    this.filter(this.bookings(), (item) => `${item.businessName} ${item.serviceName} ${item.staffName} ${item.status}`),
  );
  readonly filteredReviews = computed(() =>
    this.filter(this.reviews(), (item) => `${item.businessName} ${item.comment ?? ''} ${item.status}`),
  );
  readonly filteredPortfolioImages = computed(() =>
    this.filter(this.portfolioImages(), (item) => `${item.businessName} ${item.altText} ${item.status}`),
  );
  readonly filteredSpaceReports = computed(() =>
    this.filter(
      this.spaceReports(),
      (item) => `${item.opportunityTitle} ${item.businessName} ${item.reason} ${item.details}`,
    ),
  );
  readonly filteredAudits = computed(() =>
    this.filter(this.audits(), (item) => `${item.action} ${item.subjectType} ${item.details ?? ''}`),
  );

  constructor() {
    this.refresh();
  }

  refresh(): void {
    this.loading.set(true);
    this.loadBusinesses();
    this.loadManagedBusinesses();
    this.loadUsers(this.userPage());
    this.loadBookings();
    this.loadAudits(this.auditPage());
    this.loadModeration();
    this.loadSpaceReports();
    this.loadSafetyCases();
    this.loadAnalytics();
    this.loadProductFeedback();
    this.loadCustomerInsights();
    this.loadInsightBacklog();
    this.loadCommercial();
    this.loadCuratedCollections();
  }

  async approve(business: Business): Promise<void> {
    const reason = this.rejectionReasons[business.id]?.trim();
    if (!reason) {
      this.message.set('Add a clear approval reason before approving the business.');
      return;
    }
    if (
      !(await this.confirmation.confirm(
        `Approve ${business.tradingName}?`,
        'The business will become visible in public discovery.',
        'Approve business',
      ))
    )
      return;
    this.reviewBusiness(business, 'approve', { reason });
  }

  async reject(business: Business): Promise<void> {
    const reason = this.rejectionReasons[business.id]?.trim();
    if (!reason) {
      this.message.set('Add a clear rejection reason before rejecting the business.');
      return;
    }
    if (
      !(await this.confirmation.confirm(
        `Reject ${business.tradingName}?`,
        'The professional will need to address the reason and resubmit.',
        'Reject business',
      ))
    )
      return;
    this.reviewBusiness(business, 'reject', { reason });
  }

  async toggleBusinessStatus(business: Business): Promise<void> {
    const action = business.status === 'Suspended' ? 'reactivate' : 'suspend';
    const reason = action === 'suspend' ? this.rejectionReasons[business.id]?.trim() : undefined;
    if (action === 'suspend' && !reason) {
      this.message.set('Add a reason before suspending the business.');
      return;
    }
    if (
      !(await this.confirmation.confirm(
        `${action === 'suspend' ? 'Suspend' : 'Reactivate'} ${business.tradingName}?`,
        action === 'suspend' ? 'It will be removed from public discovery.' : 'It will return to public discovery.',
        action === 'suspend' ? 'Suspend business' : 'Reactivate business',
      ))
    )
      return;
    this.busyId.set(business.id);
    this.http
      .post(`${environment.apiUrl}/api/v1/admin/businesses/${business.id}/${action}`, reason ? { reason } : {})
      .subscribe({
        next: () => {
          this.message.set(`${business.tradingName} was ${action === 'suspend' ? 'suspended' : 'reactivated'}.`);
          this.busyId.set(null);
          this.loadManagedBusinesses();
        },
        error: () => {
          this.message.set('The business status could not be updated.');
          this.busyId.set(null);
        },
      });
  }

  async toggleDemoStatus(business: Business): Promise<void> {
    const action = business.isDemo ? 'real' : 'demo';
    if (
      !(await this.confirmation.confirm(
        `${business.isDemo ? 'Mark as a real salon' : 'Mark as a demo salon'}?`,
        business.isDemo
          ? 'The salon will no longer carry the Demo label. Its active or suspended status will not change.'
          : 'The salon will carry a visible Demo label. Its active or suspended status will not change.',
        business.isDemo ? 'Mark real' : 'Mark demo',
      ))
    )
      return;
    this.busyId.set(business.id);
    this.http.post(`${environment.apiUrl}/api/v1/admin/businesses/${business.id}/${action}`, {}).subscribe({
      next: () => {
        this.message.set(`${business.tradingName} is now marked as ${action === 'demo' ? 'demo' : 'real'}.`);
        this.busyId.set(null);
        this.loadManagedBusinesses();
      },
      error: () => {
        this.message.set('The demo classification could not be updated.');
        this.busyId.set(null);
      },
    });
  }

  async seedDemoData(): Promise<void> {
    if (
      !(await this.confirmation.confirm(
        'Create or refresh demo salons?',
        'This safely creates the six Glow demonstration salons, services, portfolio images and reviews. Existing live salons are not changed.',
        'Seed demo salons',
      ))
    )
      return;
    this.busyId.set('demo-seed');
    this.http.post<{ seeded: number }>(`${environment.apiUrl}/api/v1/admin/demo-data/seed`, {}).subscribe({
      next: (result) => {
        this.message.set(`${result.seeded} demo salons were created or refreshed.`);
        this.busyId.set(null);
        this.refresh();
      },
      error: () => {
        this.message.set('Demo data could not be created.');
        this.busyId.set(null);
      },
    });
  }

  changeUserPage(offset: number): void {
    const page = Math.max(1, this.userPage() + offset);
    this.userPage.set(page);
    this.loadUsers(page);
  }

  changeAuditPage(offset: number): void {
    const page = Math.max(1, this.auditPage() + offset);
    this.auditPage.set(page);
    this.loadAudits(page);
  }

  async moderateReview(review: ModerationReview): Promise<void> {
    const action = review.status === 'Hidden' ? 'restore' : 'hide';
    if (
      !(await this.confirmation.confirm(
        `${action === 'hide' ? 'Hide' : 'Restore'} this review?`,
        'This changes its visibility on the public business profile.',
        action === 'hide' ? 'Hide review' : 'Restore review',
      ))
    )
      return;
    this.moderate(`/api/v1/admin/reviews/${review.id}/${action}`, () => this.loadModeration());
  }

  async moderateImage(image: ModerationImage): Promise<void> {
    const action = image.status === 'Hidden' ? 'restore' : 'hide';
    if (
      !(await this.confirmation.confirm(
        `${action === 'hide' ? 'Hide' : 'Restore'} this image?`,
        'This changes its visibility in the public portfolio.',
        action === 'hide' ? 'Hide image' : 'Restore image',
      ))
    )
      return;
    this.moderate(`/api/v1/admin/portfolio-images/${image.id}/${action}`, () => this.loadModeration());
  }

  reviewSafetyCase(item: SafetyCase, status: 'UnderReview' | 'Actioned' | 'Dismissed', resolution: string): void {
    const reason = this.decisionReasons[item.id]?.trim();
    if (!reason || reason.length < 10) {
      this.message.set('Add a decision reason of at least 10 characters.');
      return;
    }
    this.busyId.set(item.id);
    this.http
      .post(`${environment.apiUrl}/api/v1/admin/safety-cases/${item.id}/decision`, { status, resolution, reason })
      .subscribe({
        next: () => {
          this.message.set('Safety case updated and added to the audit history.');
          this.busyId.set(null);
          this.loadSafetyCases();
        },
        error: () => {
          this.message.set('The safety decision could not be saved.');
          this.busyId.set(null);
        },
      });
  }

  reviewProductFeedback(
    item: ProductFeedback,
    status: 'Researching' | 'Planned' | 'Building' | 'Released' | 'NotPlanned',
    isPublic = item.isPublic,
  ): void {
    const publicTitle = this.feedbackPublicTitles[item.id]?.trim() || null;
    const publicSummary = this.feedbackPublicSummaries[item.id]?.trim() || null;
    if (isPublic && (!publicTitle || publicTitle.length < 5 || !publicSummary || publicSummary.length < 20)) {
      this.message.set('Add a public title and a privacy-safe summary of at least 20 characters.');
      return;
    }
    this.busyId.set(item.id);
    this.http
      .post(`${environment.apiUrl}/api/v1/admin/product-feedback/${item.id}/decision`, {
        status,
        note: this.feedbackNotes[item.id]?.trim() || null,
        isPublic,
        publicTitle,
        publicSummary,
      })
      .subscribe({
        next: () => {
          this.message.set('Product feedback status updated.');
          this.busyId.set(null);
          this.loadProductFeedback();
        },
        error: () => {
          this.message.set('Product feedback could not be updated.');
          this.busyId.set(null);
        },
      });
  }

  proposalStatus(item: ProductFeedback): 'Researching' | 'Planned' | 'Building' | 'Released' | 'NotPlanned' {
    return item.status === 'Received' ? 'Researching' : item.status;
  }

  createInsightBacklogItem(): void {
    if (
      this.insightTitle.trim().length < 5 ||
      this.insightEvidence.trim().length < 20 ||
      this.insightFrequency < 1 ||
      this.insightAffectedSegment.trim().length < 3 ||
      this.insightBusinessValue.trim().length < 10 ||
      this.insightPrivacySafetyAssessment.trim().length < 20
    ) {
      this.message.set('Complete every evidence, value, effort and privacy assessment field.');
      return;
    }
    this.busyId.set('insight-backlog-create');
    this.http
      .post(`${environment.apiUrl}/api/v1/admin/insight-backlog`, {
        sourceFeedbackId: this.insightSourceFeedbackId || null,
        title: this.insightTitle.trim(),
        evidence: this.insightEvidence.trim(),
        frequency: this.insightFrequency,
        affectedSegment: this.insightAffectedSegment.trim(),
        businessValue: this.insightBusinessValue.trim(),
        effort: this.insightEffort,
        privacySafetyAssessment: this.insightPrivacySafetyAssessment.trim(),
      })
      .subscribe({
        next: () => {
          this.busyId.set(null);
          this.message.set('Evidence-backed item added to the insight backlog.');
          this.insightTitle = '';
          this.insightEvidence = '';
          this.insightSourceFeedbackId = '';
          this.insightAffectedSegment = '';
          this.insightBusinessValue = '';
          this.insightPrivacySafetyAssessment = '';
          this.loadInsightBacklog();
        },
        error: () => {
          this.busyId.set(null);
          this.message.set('The insight could not be promoted to the backlog.');
        },
      });
  }

  loadHistory(item: SafetyCase): void {
    this.loadEntityHistory(item.subjectType, item.subjectId, item.subjectLabel);
  }

  loadEntityHistory(subjectType: string, subjectId: string, label: string): void {
    this.historyTitle.set(`${label} history`);
    this.http
      .get<AuditLog[]>(`${environment.apiUrl}/api/v1/admin/entity-history/${subjectType}/${subjectId}`)
      .subscribe({
        next: (history) => this.entityHistory.set(history),
        error: () => this.message.set('The entity history could not be loaded.'),
      });
  }

  createPlacement(): void {
    if (!this.placementTargetId || !this.placementStartsAt || !this.placementEndsAt || !this.placementLabel.trim()) {
      this.message.set('Choose a target, label and placement dates.');
      return;
    }
    this.busyId.set('placement-create');
    this.http
      .post<FeaturedPlacement>(`${environment.apiUrl}/api/v1/admin/featured-placements`, {
        targetType: this.placementTargetType,
        targetId: this.placementTargetId,
        label: this.placementLabel.trim(),
        startsAtUtc: new Date(this.placementStartsAt).toISOString(),
        endsAtUtc: new Date(this.placementEndsAt).toISOString(),
        priority: this.placementPriority,
        previewMonthlyPrice: this.placementPreviewPrice,
      })
      .subscribe({
        next: () => {
          this.message.set('Featured preview created. It is labelled and no billing was started.');
          this.busyId.set(null);
          this.loadCommercial();
        },
        error: () => {
          this.message.set(
            'The placement could not be created. Check the target, dates and three-placement fairness limit.',
          );
          this.busyId.set(null);
        },
      });
  }

  setPlacementStatus(item: FeaturedPlacement): void {
    const status = item.status === 'Active' ? 'Paused' : 'Active';
    this.busyId.set(item.id);
    this.http.post(`${environment.apiUrl}/api/v1/admin/featured-placements/${item.id}/${status}`, {}).subscribe({
      next: () => {
        this.message.set(`Placement ${status.toLowerCase()}.`);
        this.busyId.set(null);
        this.loadCommercial();
      },
      error: () => {
        this.message.set('The placement status could not be updated.');
        this.busyId.set(null);
      },
    });
  }

  createCuratedCollection(): void {
    if (
      !this.collectionTitle.trim() ||
      !this.collectionDescription.trim() ||
      !this.collectionStartsAt ||
      !this.collectionEndsAt ||
      !this.collectionBusinessIds.length
    ) {
      this.message.set('Complete the collection details and choose at least one approved salon.');
      return;
    }
    this.busyId.set('collection-create');
    this.http
      .post<CuratedCollection>(`${environment.apiUrl}/api/v1/admin/discovery-collections`, {
        title: this.collectionTitle.trim(),
        description: this.collectionDescription.trim(),
        startsAtUtc: new Date(this.collectionStartsAt).toISOString(),
        endsAtUtc: new Date(this.collectionEndsAt).toISOString(),
        businessIds: this.collectionBusinessIds,
      })
      .subscribe({
        next: () => {
          this.message.set('Seasonal discovery collection created.');
          this.busyId.set(null);
          this.collectionTitle = '';
          this.collectionDescription = '';
          this.collectionBusinessIds = [];
          this.loadCuratedCollections();
        },
        error: () => {
          this.message.set('The collection could not be created. Check its dates and approved salons.');
          this.busyId.set(null);
        },
      });
  }

  setCollectionActive(item: CuratedCollection): void {
    this.busyId.set(item.id);
    this.http
      .post(`${environment.apiUrl}/api/v1/admin/discovery-collections/${item.id}/${!item.isActive}`, {})
      .subscribe({
        next: () => {
          this.busyId.set(null);
          this.loadCuratedCollections();
        },
        error: () => {
          this.busyId.set(null);
          this.message.set('The collection status could not be changed.');
        },
      });
  }

  private reviewBusiness(business: Business, action: 'approve' | 'reject', body: object): void {
    this.busyId.set(business.id);
    this.message.set(null);
    this.http.post(`${environment.apiUrl}/api/v1/admin/businesses/${business.id}/${action}`, body).subscribe({
      next: () => {
        this.pendingBusinesses.update((items) => items.filter((item) => item.id !== business.id));
        this.message.set(`${business.tradingName} was ${action === 'approve' ? 'approved' : 'rejected'}.`);
        this.busyId.set(null);
      },
      error: () => {
        this.message.set('The review could not be saved. Refresh and try again.');
        this.busyId.set(null);
      },
    });
  }

  private loadBusinesses(): void {
    this.http.get<Business[]>(`${environment.apiUrl}/api/v1/admin/businesses/pending`).subscribe({
      next: (items) => this.pendingBusinesses.set(items),
      error: () => this.message.set('Administrator access is required or applications could not be loaded.'),
    });
  }

  private loadManagedBusinesses(): void {
    this.http.get<Business[]>(`${environment.apiUrl}/api/v1/admin/businesses`).subscribe({
      next: (items) => this.managedBusinesses.set(items.filter((item) => item.status !== 'PendingReview')),
      error: () => this.message.set('Business management data could not be loaded.'),
    });
  }

  private loadUsers(page: number): void {
    this.http
      .get<AdminUser[]>(`${environment.apiUrl}/api/v1/admin/users`, { params: this.pagination(page) })
      .subscribe({
        next: (items) => this.users.set(items),
        error: () => this.message.set('Support users could not be loaded.'),
      });
  }

  private loadBookings(): void {
    this.http.get<Booking[]>(`${environment.apiUrl}/api/v1/admin/bookings`).subscribe({
      next: (items) => this.bookings.set(items),
      error: () => this.message.set('Bookings could not be loaded.'),
    });
  }

  private loadAudits(page: number): void {
    this.http
      .get<AuditLog[]>(`${environment.apiUrl}/api/v1/admin/audit-logs`, { params: this.pagination(page) })
      .subscribe({
        next: (items) => {
          this.audits.set(items);
          this.loading.set(false);
        },
        error: () => {
          this.message.set('Audit activity could not be loaded.');
          this.loading.set(false);
        },
      });
  }

  private loadModeration(): void {
    this.http.get<ModerationReview[]>(`${environment.apiUrl}/api/v1/admin/reviews`).subscribe({
      next: (items) => this.reviews.set(items),
      error: () => this.message.set('Review moderation could not be loaded.'),
    });
    this.http.get<ModerationImage[]>(`${environment.apiUrl}/api/v1/admin/portfolio-images`).subscribe({
      next: (items) => this.portfolioImages.set(items),
      error: () => this.message.set('Portfolio moderation could not be loaded.'),
    });
  }

  private loadSpaceReports(): void {
    this.http.get<SpaceReport[]>(`${environment.apiUrl}/api/v1/admin/space-reports`).subscribe({
      next: (items) => this.spaceReports.set(items),
      error: () => this.message.set('Glow Spaces safety reports could not be loaded.'),
    });
  }

  private loadSafetyCases(): void {
    this.http.get<SafetyCase[]>(`${environment.apiUrl}/api/v1/admin/safety-cases`).subscribe({
      next: (items) => this.safetyCases.set(items),
      error: () => this.message.set('Safety cases could not be loaded.'),
    });
  }

  private loadAnalytics(): void {
    this.http
      .get<ExperienceAnalytics>(`${environment.apiUrl}/api/v1/admin/experience-analytics?periodDays=30`)
      .subscribe({
        next: (item) => this.analytics.set(item),
        error: () => this.message.set('Experience analytics could not be loaded.'),
      });
  }

  private loadProductFeedback(): void {
    this.http.get<ProductFeedback[]>(`${environment.apiUrl}/api/v1/admin/product-feedback`).subscribe({
      next: (items) => {
        this.productFeedback.set(items);
        for (const item of items) {
          this.feedbackNotes[item.id] = item.adminNote ?? '';
          this.feedbackPublicTitles[item.id] = item.publicTitle ?? '';
          this.feedbackPublicSummaries[item.id] = item.publicSummary ?? '';
        }
      },
      error: () => this.message.set('Product feedback could not be loaded.'),
    });
  }

  private loadCustomerInsights(): void {
    this.http.get<CustomerInsights>(`${environment.apiUrl}/api/v1/admin/customer-insights?periodDays=90`).subscribe({
      next: (item) => this.customerInsights.set(item),
      error: () => this.message.set('Customer insights could not be loaded.'),
    });
  }

  private loadInsightBacklog(): void {
    this.http.get<InsightBacklogItem[]>(`${environment.apiUrl}/api/v1/admin/insight-backlog`).subscribe({
      next: (items) => this.insightBacklog.set(items),
      error: () => this.message.set('The insight backlog could not be loaded.'),
    });
  }

  private loadCommercial(): void {
    this.http
      .get<FeaturedPlacement[]>(`${environment.apiUrl}/api/v1/admin/featured-placements`)
      .subscribe({ next: (items) => this.placements.set(items) });
    this.http
      .get<CommercialInsights>(`${environment.apiUrl}/api/v1/admin/commercial-insights?periodDays=30`)
      .subscribe({ next: (item) => this.commercialInsights.set(item) });
    this.http
      .get<SpaceTarget[]>(`${environment.apiUrl}/api/v1/spaces`)
      .subscribe({ next: (items) => this.spaceTargets.set(items) });
  }

  private loadCuratedCollections(): void {
    this.http
      .get<CuratedCollection[]>(`${environment.apiUrl}/api/v1/admin/discovery-collections`)
      .subscribe({ next: (items) => this.curatedCollections.set(items) });
  }

  private moderate(path: string, complete: () => void): void {
    this.http.post(`${environment.apiUrl}${path}`, {}).subscribe({
      next: () => {
        this.message.set('Moderation status updated.');
        complete();
      },
      error: () => this.message.set('The moderation status could not be updated.'),
    });
  }

  private pagination(page: number): HttpParams {
    return new HttpParams().set('page', page).set('pageSize', this.pageSize);
  }

  private filter<T>(items: T[], text: (item: T) => string): T[] {
    const term = this.search().trim().toLowerCase();
    return term ? items.filter((item) => text(item).toLowerCase().includes(term)) : items;
  }
}
