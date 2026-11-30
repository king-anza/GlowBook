import { CurrencyPipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { IonButton, IonContent, IonHeader, IonTitle, IonToolbar } from '@ionic/angular';

import { environment } from '../../../environments/environment';
import { ExperienceAnalyticsService } from '../../core/analytics/experience-analytics.service';
import { AuthService } from '../../core/auth/auth.service';
import { ProfessionalNavComponent } from '../professional/professional-nav.component';

type PlanName = 'Free' | 'Growth' | 'Pro';
type Concept = 'Loyalty' | 'Referral' | 'Voucher';
interface Plan {
  plan: PlanName;
  name: string;
  previewMonthlyPrice: number;
  summary: string;
  features: string[];
  available: boolean;
  notice: string;
}
interface PlanInterest {
  plan: PlanName;
  updatedAtUtc: string;
}
interface ConceptCard {
  concept: Concept;
  name: string;
  benefit: string;
  rules: string;
  control: string;
  expiry: string;
  accounting: string;
}

@Component({
  selector: 'app-pricing',
  templateUrl: './pricing.page.html',
  styleUrl: './pricing.page.scss',
  imports: [CurrencyPipe, RouterLink, IonButton, IonContent, IonHeader, IonTitle, IonToolbar, ProfessionalNavComponent],
})
export class PricingPage {
  private readonly http = inject(HttpClient);
  private readonly analytics = inject(ExperienceAnalyticsService);
  readonly auth = inject(AuthService);
  readonly plans = signal<Plan[]>([]);
  readonly selectedPlan = signal<PlanName | null>(null);
  readonly conceptInterests = signal<ReadonlySet<Concept>>(new Set());
  readonly busy = signal<string | null>(null);
  readonly message = signal<string | null>(null);
  readonly concepts: ConceptCard[] = [
    {
      concept: 'Loyalty',
      name: 'Loyalty visits',
      benefit: 'Preview recognition for repeat appointments.',
      rules: 'Draft: an eligible completed booking would count once after its dispute window.',
      control: 'Device and account velocity checks; reversals for cancelled or disputed bookings.',
      expiry: 'Draft credits would expire after 12 inactive months with advance notice.',
      accounting: 'Any future reward creates a salon-funded liability that must be reconciled.',
    },
    {
      concept: 'Referral',
      name: 'Client referrals',
      benefit: 'Preview a transparent invite-and-reward journey.',
      rules: 'Draft: both people must be unique verified customers and the new client must complete a first booking.',
      control: 'No self-referrals, duplicate devices or reward stacking; suspicious activity is held for review.',
      expiry: 'Draft referral eligibility would expire 60 days after invitation.',
      accounting: 'Future rewards would be recognised only after the qualifying booking is complete.',
    },
    {
      concept: 'Voucher',
      name: 'Salon vouchers',
      benefit: 'Explore prepaid gifting without creating a balance.',
      rules: 'Draft: salon-specific, transferable once and redeemable only against eligible services.',
      control: 'Single-use signed codes, redemption audit trail and manual fraud review.',
      expiry: 'Draft vouchers would show a clear validity date and applicable consumer-law treatment.',
      accounting: 'Future proceeds would remain deferred revenue until redemption or lawful expiry.',
    },
  ];

  constructor() {
    this.analytics.record('PlanComparisonViewed');
    this.http.get<Plan[]>(`${environment.apiUrl}/api/v1/commercial/plans`).subscribe({
      next: (plans) => this.plans.set(plans),
      error: () => this.message.set('Plan previews could not be loaded. Please try again.'),
    });
    if (this.auth.hasRole('Professional'))
      this.http
        .get<PlanInterest | null>(`${environment.apiUrl}/api/v1/professional/commercial/plan-interest`)
        .subscribe((value) => this.selectedPlan.set(value?.plan ?? null));
    if (this.auth.isAuthenticated())
      this.http
        .get<Concept[]>(`${environment.apiUrl}/api/v1/commercial/concept-interests`)
        .subscribe((values) => this.conceptInterests.set(new Set(values)));
  }

  registerPlanInterest(plan: PlanName): void {
    if (!this.auth.hasRole('Professional') || plan === 'Free') return;
    this.busy.set(plan);
    this.message.set(null);
    this.http
      .put<PlanInterest>(`${environment.apiUrl}/api/v1/professional/commercial/plan-interest/${plan}`, {})
      .subscribe({
        next: (value) => {
          this.selectedPlan.set(value.plan);
          this.busy.set(null);
          this.message.set(`Interest in ${plan} saved. Nothing has been charged or activated.`);
        },
        error: () => {
          this.busy.set(null);
          this.message.set('We could not save your plan interest.');
        },
      });
  }

  registerConceptInterest(concept: Concept): void {
    if (!this.auth.isAuthenticated()) return;
    this.busy.set(concept);
    this.message.set(null);
    this.http.put<void>(`${environment.apiUrl}/api/v1/commercial/concept-interests/${concept}`, {}).subscribe({
      next: () => {
        this.conceptInterests.update((values) => new Set([...values, concept]));
        this.busy.set(null);
        this.message.set('Thanks — your research interest is saved. No reward, code or balance was created.');
      },
      error: () => {
        this.busy.set(null);
        this.message.set('We could not save your research interest.');
      },
    });
  }
}
