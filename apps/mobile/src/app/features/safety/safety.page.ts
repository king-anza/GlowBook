import { DatePipe } from '@angular/common';
import { HttpClient } from '@angular/common/http';
import { Component, inject, signal } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, RouterLink } from '@angular/router';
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
import { FormBehaviorDirective } from '../../core/ui/form-behavior.directive';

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
  updatedAtUtc: string;
}

@Component({
  selector: 'app-safety',
  templateUrl: './safety.page.html',
  styleUrls: ['./safety.page.scss'],
  imports: [
    DatePipe,
    ReactiveFormsModule,
    RouterLink,
    FormBehaviorDirective,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonContent,
    IonItem,
    IonInput,
    IonSelect,
    IonSelectOption,
    IonTextarea,
    IonButton,
  ],
})
export class SafetyPage {
  private readonly http = inject(HttpClient);
  private readonly route = inject(ActivatedRoute);
  private readonly fb = inject(FormBuilder);
  readonly cases = signal<SafetyCase[]>([]);
  readonly blockedBusinesses = signal<string[]>([]);
  readonly loading = signal(true);
  readonly submitting = signal(false);
  readonly message = signal<string | null>(null);
  readonly error = signal<string | null>(null);
  readonly form = this.fb.nonNullable.group({
    subjectType: [this.route.snapshot.queryParamMap.get('subjectType') ?? 'Business', Validators.required],
    subjectId: [
      this.route.snapshot.queryParamMap.get('subjectId') ?? '',
      [Validators.required, Validators.pattern(/^[0-9a-f-]{36}$/i)],
    ],
    category: [this.route.snapshot.queryParamMap.get('category') ?? 'FakeListing', Validators.required],
    details: ['', [Validators.required, Validators.minLength(20), Validators.maxLength(1500)]],
  });

  constructor() {
    this.load();
  }

  load(): void {
    this.loading.set(true);
    this.http.get<SafetyCase[]>(`${environment.apiUrl}/api/v1/safety/cases`).subscribe({
      next: (items) => {
        this.cases.set(items);
        this.loading.set(false);
      },
      error: () => {
        this.error.set('Your safety cases could not be loaded.');
        this.loading.set(false);
      },
    });
    this.http.get<string[]>(`${environment.apiUrl}/api/v1/safety/blocks/businesses`).subscribe({
      next: (items) => this.blockedBusinesses.set(items),
      error: () => undefined,
    });
  }

  submit(): void {
    if (this.form.invalid || this.submitting()) {
      this.form.markAllAsTouched();
      return;
    }
    this.submitting.set(true);
    this.error.set(null);
    this.http.post<SafetyCase>(`${environment.apiUrl}/api/v1/safety/cases`, this.form.getRawValue()).subscribe({
      next: (item) => {
        this.cases.update((items) => [item, ...items]);
        this.form.controls.details.reset('');
        this.message.set('Your report was submitted. Its status will remain visible here.');
        this.submitting.set(false);
      },
      error: () => {
        this.error.set('The report could not be submitted. Check the reference and avoid duplicate open reports.');
        this.submitting.set(false);
      },
    });
  }

  unblock(id: string): void {
    this.http.delete(`${environment.apiUrl}/api/v1/safety/blocks/businesses/${id}`).subscribe({
      next: () => {
        this.blockedBusinesses.update((items) => items.filter((item) => item !== id));
        this.message.set('The business was unblocked.');
      },
      error: () => this.error.set('The business could not be unblocked.'),
    });
  }
}
