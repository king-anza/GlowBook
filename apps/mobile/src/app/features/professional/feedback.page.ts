import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  IonButton,
  IonContent,
  IonHeader,
  IonItem,
  IonList,
  IonSelect,
  IonSelectOption,
  IonTextarea,
  IonTitle,
  IonToolbar,
} from '@ionic/angular';

import { environment } from '../../../environments/environment';
import { FeedbackBannerComponent } from '../../core/ui/feedback-banner.component';
import { FormBehaviorDirective } from '../../core/ui/form-behavior.directive';

import { ProfessionalNavComponent } from './professional-nav.component';

type ProviderFeedbackKind = 'Suggestion' | 'Trend';

@Component({
  selector: 'app-professional-feedback',
  templateUrl: './feedback.page.html',
  imports: [
    ReactiveFormsModule,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonContent,
    IonButton,
    IonItem,
    IonList,
    IonSelect,
    IonSelectOption,
    IonTextarea,
    FeedbackBannerComponent,
    FormBehaviorDirective,
    ProfessionalNavComponent,
  ],
})
export class ProfessionalFeedbackPage {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);
  readonly kind = signal<ProviderFeedbackKind>('Suggestion');
  readonly busy = signal(false);
  readonly message = signal<string | null>(null);
  readonly error = signal<string | null>(null);
  readonly suggestionCategories = ['Calendar', 'Portfolio', 'Promotion', 'Staff', 'Reminder', 'Reporting', 'Other'];
  readonly trendCategories = ['OfflineDemand', 'SeasonalChange', 'MissingService', 'PriceObjection', 'Other'];
  readonly form = this.fb.nonNullable.group({
    category: ['Calendar', Validators.required],
    details: ['', [Validators.required, Validators.minLength(20), Validators.maxLength(1500)]],
  });

  setKind(kind: ProviderFeedbackKind): void {
    this.kind.set(kind);
    this.form.controls.category.setValue(kind === 'Suggestion' ? 'Calendar' : 'OfflineDemand');
    this.message.set(null);
    this.error.set(null);
  }

  submit(): void {
    if (this.form.invalid || this.busy()) return this.form.markAllAsTouched();
    this.busy.set(true);
    this.message.set(null);
    this.error.set(null);
    const value = this.form.getRawValue();
    const endpoint = this.kind() === 'Suggestion' ? 'suggestions' : 'trends';
    this.http
      .post(`${environment.apiUrl}/api/v1/professional/feedback/${endpoint}`, {
        category: value.category,
        details: value.details.trim(),
      })
      .subscribe({
        next: () => {
          this.busy.set(false);
          this.message.set(
            this.kind() === 'Suggestion'
              ? 'Your studio suggestion was sent for review.'
              : 'Thank you. The demand signal was recorded.',
          );
          this.form.controls.details.reset();
        },
        error: () => {
          this.busy.set(false);
          this.error.set('Your feedback could not be sent. Check the details and try again.');
        },
      });
  }

  categoryLabel(category: string): string {
    const labels: Record<string, string> = {
      OfflineDemand: 'Offline demand',
      SeasonalChange: 'Seasonal change',
      MissingService: 'Missing service',
      PriceObjection: 'Price objection',
    };
    return labels[category] ?? category;
  }
}
