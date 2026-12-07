import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
import {
  IonButton,
  IonCheckbox,
  IonContent,
  IonInput,
  IonItem,
  IonList,
  IonSelect,
  IonSelectOption,
  IonTextarea,
} from '@ionic/angular';

import { environment } from '../../../environments/environment';
import { FeedbackBannerComponent } from '../../core/ui/feedback-banner.component';
import { FormBehaviorDirective } from '../../core/ui/form-behavior.directive';

type FeedbackKind = 'Suggestion' | 'SearchGap';
interface ProductProposal {
  id: string;
  category: string;
  status: 'Received' | 'Researching' | 'Planned' | 'Building' | 'Released' | 'NotPlanned';
  title: string;
  summary: string;
  voteCount: number;
  hasVoted: boolean;
  updatedAtUtc: string;
}

@Component({
  selector: 'app-product-feedback',
  templateUrl: './feedback.page.html',
  imports: [
    ReactiveFormsModule,
    RouterLink,
    IonButton,
    IonCheckbox,
    IonContent,
    IonInput,
    IonItem,
    IonList,
    IonSelect,
    IonSelectOption,
    IonTextarea,
    FeedbackBannerComponent,
    FormBehaviorDirective,
  ],
})
export class FeedbackPage {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly fb = inject(FormBuilder);
  readonly kind = signal<FeedbackKind>(
    this.route.snapshot.queryParamMap.get('kind') === 'SearchGap' ? 'SearchGap' : 'Suggestion',
  );
  readonly message = signal<string | null>(null);
  readonly error = signal<string | null>(null);
  readonly busy = signal(false);
  readonly proposals = signal<ProductProposal[]>([]);
  readonly votingId = signal<string | null>(null);
  readonly suggestionCategories = ['Feature', 'Service', 'Provider', 'BookingFriction', 'Other'];
  readonly searchCategories = ['Style', 'Specialist', 'PriceRange', 'Location', 'HomeService', 'Availability', 'Other'];
  readonly form = this.fb.nonNullable.group({
    category: [this.kind() === 'SearchGap' ? 'Style' : 'Feature', Validators.required],
    details: [
      '',
      [Validators.required, Validators.minLength(20), Validators.maxLength(this.kind() === 'SearchGap' ? 1000 : 1500)],
    ],
    anonymous: [false],
    searchTerm: [this.route.snapshot.queryParamMap.get('searchTerm') ?? '', Validators.maxLength(150)],
    city: [this.route.snapshot.queryParamMap.get('city') ?? '', Validators.maxLength(100)],
    minimumPrice: [this.numberParam('minimumPrice'), [Validators.min(0), Validators.max(999999.99)]],
    maximumPrice: [this.numberParam('maximumPrice'), [Validators.min(0), Validators.max(999999.99)]],
  });

  constructor() {
    this.loadProposals();
  }

  setKind(kind: FeedbackKind): void {
    this.kind.set(kind);
    this.form.controls.category.setValue(kind === 'SearchGap' ? 'Style' : 'Feature');
    this.form.controls.details.setValidators([
      Validators.required,
      Validators.minLength(20),
      Validators.maxLength(kind === 'SearchGap' ? 1000 : 1500),
    ]);
    this.form.controls.details.updateValueAndValidity();
    this.message.set(null);
    this.error.set(null);
  }

  submit(): void {
    if (this.form.invalid || this.busy()) return this.form.markAllAsTouched();
    const value = this.form.getRawValue();
    const searchGap = this.kind() === 'SearchGap';
    if (
      searchGap &&
      value.minimumPrice !== null &&
      value.maximumPrice !== null &&
      value.minimumPrice > value.maximumPrice
    ) {
      this.error.set('The minimum price cannot be higher than the maximum price.');
      return;
    }
    this.busy.set(true);
    this.message.set(null);
    this.error.set(null);
    const endpoint = searchGap ? 'search-gaps' : 'suggestions';
    const body = searchGap
      ? {
          category: value.category,
          details: value.details.trim(),
          searchTerm: value.searchTerm.trim() || null,
          city: value.city.trim() || null,
          minimumPrice: value.minimumPrice,
          maximumPrice: value.maximumPrice,
        }
      : { category: value.category, details: value.details.trim(), anonymous: value.anonymous };
    this.http.post(`${environment.apiUrl}/api/v1/feedback/${endpoint}`, body).subscribe({
      next: () => {
        this.busy.set(false);
        this.message.set(
          searchGap
            ? 'Thank you. Your missing-search feedback was recorded.'
            : 'Thank you. Your suggestion was sent for review.',
        );
        this.form.controls.details.reset();
      },
      error: (response: { status?: number }) => {
        this.busy.set(false);
        this.error.set(
          response.status === 401
            ? 'Sign in before sending a product suggestion.'
            : 'Your feedback could not be sent. Check the details and try again.',
        );
      },
    });
  }

  toggleVote(proposal: ProductProposal): void {
    if (this.votingId()) return;
    this.votingId.set(proposal.id);
    const request = proposal.hasVoted
      ? this.http.delete(`${environment.apiUrl}/api/v1/feedback/proposals/${proposal.id}/vote`)
      : this.http.put(`${environment.apiUrl}/api/v1/feedback/proposals/${proposal.id}/vote`, {});
    request.subscribe({
      next: () => {
        this.votingId.set(null);
        this.proposals.update((items) =>
          items.map((item) =>
            item.id === proposal.id
              ? { ...item, hasVoted: !item.hasVoted, voteCount: item.voteCount + (item.hasVoted ? -1 : 1) }
              : item,
          ),
        );
      },
      error: (response: { status?: number }) => {
        this.votingId.set(null);
        this.error.set(
          response.status === 401 ? 'Sign in to support a proposal.' : 'Your support could not be updated.',
        );
      },
    });
  }

  private loadProposals(): void {
    this.http.get<ProductProposal[]>(`${environment.apiUrl}/api/v1/feedback/proposals`).subscribe({
      next: (items) => this.proposals.set(items),
      error: () => this.error.set('Community proposals could not be loaded.'),
    });
  }

  private numberParam(name: string): number | null {
    const value = this.route.snapshot.queryParamMap.get(name);
    if (value === null || value === '') return null;
    const number = Number(value);
    return Number.isFinite(number) && number >= 0 ? number : null;
  }
}
