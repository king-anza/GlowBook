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

  private numberParam(name: string): number | null {
    const value = this.route.snapshot.queryParamMap.get(name);
    if (value === null || value === '') return null;
    const number = Number(value);
    return Number.isFinite(number) && number >= 0 ? number : null;
  }
}
