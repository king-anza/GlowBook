import type { HttpErrorResponse } from '@angular/common/http';
import { HttpClient } from '@angular/common/http';
import { Component, inject, signal, viewChild } from '@angular/core';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import {
  IonButton,
  IonCheckbox,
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
import { finalize } from 'rxjs';

import { environment } from '../../../environments/environment';
import { ConfirmationService } from '../../core/ui/confirmation.service';
import { FormBehaviorDirective } from '../../core/ui/form-behavior.directive';
import { PortfolioImageDirective } from '../../core/ui/portfolio-image.directive';

import { ProfessionalNavComponent } from './professional-nav.component';

interface BusinessProfile {
  tradingName: string;
  description: string;
  cancellationPolicy: string;
  publicEmail: string | null;
  publicPhone: string | null;
  status: string;
  concurrencyToken: string;
  location: {
    addressLine1: string;
    addressLine2: string | null;
    suburb: string;
    city: string;
    province: string;
    postalCode: string;
    latitude: number | null;
    longitude: number | null;
  };
  staff: { id: string; displayName: string }[];
}
interface PortfolioImage {
  id: string;
  imageUrl: string;
  altText: string;
  displayOrder: number;
  status: string;
  consentConfirmed: boolean;
  staffMemberId: string | null;
  tags: string[];
}

@Component({
  selector: 'app-professional-profile',
  templateUrl: './profile.page.html',
  styleUrls: ['./profile.page.scss'],
  imports: [
    PortfolioImageDirective,
    ReactiveFormsModule,
    FormBehaviorDirective,
    IonHeader,
    IonToolbar,
    IonTitle,
    IonContent,
    IonItem,
    IonSelect,
    IonSelectOption,
    IonInput,
    IonTextarea,
    IonButton,
    IonCheckbox,
    ProfessionalNavComponent,
  ],
})
export class ProfilePage {
  private readonly http = inject(HttpClient);
  private readonly fb = inject(FormBuilder);
  private readonly confirmation = inject(ConfirmationService);
  readonly status = signal('Draft');
  readonly concurrencyToken = signal<string | null>(null);
  private readonly content = viewChild(IonContent);
  readonly notice = signal<{ kind: 'error' | 'success' | 'info'; messages: string[] } | null>(null);
  readonly submitting = signal(false);
  readonly profileReady = signal(false);
  readonly saving = signal(false);
  readonly uploading = signal(false);
  readonly provinces = [
    'Eastern Cape',
    'Free State',
    'Gauteng',
    'KwaZulu-Natal',
    'Limpopo',
    'Mpumalanga',
    'North West',
    'Northern Cape',
    'Western Cape',
  ];
  readonly portfolioImages = signal<PortfolioImage[]>([]);
  readonly staff = signal<{ id: string; displayName: string }[]>([]);
  readonly locationCoordinates = signal<{ latitude: number; longitude: number } | null>(null);
  readonly locating = signal(false);
  readonly form = this.fb.nonNullable.group({
    tradingName: ['', Validators.maxLength(150)],
    description: ['', Validators.maxLength(2000)],
    cancellationPolicy: ['', Validators.maxLength(2000)],
    publicEmail: ['', [Validators.email, Validators.maxLength(256)]],
    publicPhone: ['', Validators.maxLength(30)],
    addressLine1: ['', Validators.maxLength(150)],
    addressLine2: ['', Validators.maxLength(150)],
    suburb: ['', Validators.maxLength(100)],
    city: ['', Validators.maxLength(100)],
    province: [''],
    postalCode: ['', Validators.pattern(/^\d{4}$/)],
  });
  readonly portfolioForm = this.fb.nonNullable.group({
    altText: ['', [Validators.required, Validators.maxLength(200)]],
    displayOrder: [0, [Validators.required, Validators.min(0), Validators.max(9)]],
    consentConfirmed: [false, [Validators.required, Validators.requiredTrue]],
    staffMemberId: [''],
    tags: ['', Validators.maxLength(320)],
  });

  constructor() {
    this.http.get<BusinessProfile>(`${environment.apiUrl}/api/v1/professional/business`).subscribe({
      next: (profile) => {
        this.status.set(profile.status);
        this.staff.set(profile.staff);
        this.concurrencyToken.set(profile.concurrencyToken);
        if (typeof profile.location.latitude === 'number' && typeof profile.location.longitude === 'number')
          this.locationCoordinates.set({ latitude: profile.location.latitude, longitude: profile.location.longitude });
        this.form.setValue({
          tradingName: profile.tradingName,
          description: profile.description,
          cancellationPolicy: profile.cancellationPolicy,
          publicEmail: profile.publicEmail ?? '',
          publicPhone: profile.publicPhone ?? '',
          addressLine1: profile.location.addressLine1,
          addressLine2: profile.location.addressLine2 ?? '',
          suburb: profile.location.suburb,
          city: profile.location.city,
          province: profile.location.province,
          postalCode: profile.location.postalCode,
        });
        this.profileReady.set(true);
      },
      error: (error: HttpErrorResponse) => {
        if (error.status === 404) this.profileReady.set(true);
        else
          this.showError(
            ...this.requestErrors(error, 'Your studio profile could not be loaded. Reload the page to try again.'),
          );
      },
    });
    this.loadPortfolio();
  }

  save(): void {
    if (!this.profileReady() || this.saving()) return;
    if (this.form.invalid) {
      this.form.markAllAsTouched();
      this.showError(...this.draftFieldErrors());
      return;
    }
    const value = this.form.getRawValue();
    this.saving.set(true);
    this.notice.set(null);
    const body = {
      tradingName: value.tradingName.trim(),
      description: value.description.trim(),
      cancellationPolicy: value.cancellationPolicy.trim(),
      publicEmail: value.publicEmail.trim() || null,
      publicPhone: value.publicPhone.trim() || null,
      location: {
        addressLine1: value.addressLine1.trim(),
        addressLine2: value.addressLine2.trim() || null,
        suburb: value.suburb.trim(),
        city: value.city.trim(),
        province: value.province.trim(),
        postalCode: value.postalCode.trim(),
        latitude: this.locationCoordinates()?.latitude ?? null,
        longitude: this.locationCoordinates()?.longitude ?? null,
      },
      concurrencyToken: this.concurrencyToken(),
    };
    this.http
      .request<BusinessProfile>(
        this.concurrencyToken() ? 'PATCH' : 'POST',
        `${environment.apiUrl}/api/v1/professional/business`,
        { body },
      )
      .pipe(finalize(() => this.saving.set(false)))
      .subscribe({
        next: (profile) => {
          this.status.set(profile.status);
          this.staff.set(profile.staff);
          this.concurrencyToken.set(profile.concurrencyToken);
          if (
            Object.entries(this.form.getRawValue()).every(
              ([key, current]) => current === value[key as keyof typeof value],
            )
          )
            this.form.markAsPristine();
          this.showNotice('success', 'Profile saved.');
        },
        error: (error: HttpErrorResponse) =>
          this.showError(
            ...(error.status === 409
              ? ['This profile changed since you opened it. Copy your edits, then reload the page and try again.']
              : this.requestErrors(
                  error,
                  'The server couldn’t save your profile. Your edits are still here. Try again.',
                )),
          ),
      });
  }

  useCurrentLocation(): void {
    if (typeof navigator === 'undefined' || !navigator.geolocation) {
      this.showError('Location is not supported on this device.');
      return;
    }
    this.locating.set(true);
    this.showNotice('info', 'Requesting the studio location…');
    navigator.geolocation.getCurrentPosition(
      (position) => {
        this.locationCoordinates.set({ latitude: position.coords.latitude, longitude: position.coords.longitude });
        this.locating.set(false);
        this.showNotice('info', 'Studio coordinates captured. Save the profile to apply them.');
      },
      () => {
        this.locating.set(false);
        this.showError('Location permission was declined or the studio location could not be determined.');
      },
      { enableHighAccuracy: true, timeout: 15_000, maximumAge: 60_000 },
    );
  }

  submitForReview(): void {
    if (this.submitting() || this.saving()) return;

    const value = this.form.getRawValue();
    const required = {
      tradingName: 'Trading name',
      description: 'Description',
      cancellationPolicy: 'Cancellation policy',
      addressLine1: 'Address',
      suburb: 'Suburb',
      city: 'City',
      province: 'Province',
      postalCode: 'Postal code',
    };
    const messages = Object.entries(required)
      .filter(([field]) => !value[field as keyof typeof required].trim())
      .map(([, label]) => `${label} is required for review.`);
    if (!value.publicEmail.trim() && !value.publicPhone.trim())
      messages.push('Enter a public email address or phone number.');
    if (messages.length || this.form.invalid) {
      this.form.markAllAsTouched();
      this.showError(...messages, ...this.draftFieldErrors());
      return;
    }
    if (this.form.dirty || !this.concurrencyToken()) {
      this.showError('Save your profile changes before submitting for review.');
      return;
    }

    this.submitting.set(true);
    this.notice.set(null);
    this.http
      .post<void>(`${environment.apiUrl}/api/v1/professional/business/submit`, {})
      .pipe(finalize(() => this.submitting.set(false)))
      .subscribe({
        next: () => {
          this.status.set('PendingReview');
          this.showNotice('success', 'Submitted for review.');
        },
        error: (error: HttpErrorResponse) =>
          this.showError(...this.requestErrors(error, 'The server couldn’t submit your profile. Try again.')),
      });
  }

  async addPortfolioImage(input: HTMLInputElement): Promise<void> {
    if (this.uploading()) return;
    const file = input.files?.[0];
    if (!file || !['image/jpeg', 'image/png', 'image/webp'].includes(file.type) || file.size > 5 * 1024 * 1024) {
      this.showError('Choose a JPG, PNG or WebP image up to 5 MB.');
      return;
    }
    if (!this.concurrencyToken()) {
      this.showError('Save your studio draft before adding a portfolio image.');
      return;
    }
    if (
      this.portfolioForm.invalid ||
      !this.portfolioForm.controls.altText.value.trim() ||
      !Number.isInteger(this.portfolioForm.controls.displayOrder.value)
    ) {
      this.portfolioForm.markAllAsTouched();
      const { altText, displayOrder, consentConfirmed, tags } = this.portfolioForm.controls;
      const issues = [];
      if (altText.invalid || !altText.value.trim()) issues.push('Enter an image description of up to 200 characters.');
      if (displayOrder.invalid || !Number.isInteger(displayOrder.value))
        issues.push('Enter an image position from 0 to 9.');
      if (consentConfirmed.invalid) issues.push('Confirm that everyone shown consented to publication.');
      if (tags.invalid) issues.push('Keep the tags to 320 characters in total.');
      this.showError(...issues);
      return;
    }
    const { tags, staffMemberId, ...metadata } = this.portfolioForm.getRawValue();
    const imageTags = tags
      .split(',')
      .map((item) => item.trim())
      .filter(Boolean);
    if (imageTags.length > 8 || imageTags.some((tag) => tag.length > 40)) {
      this.showError('Enter up to eight tags of 40 characters each.');
      return;
    }

    this.uploading.set(true);
    this.notice.set(null);
    try {
      const content = await this.readImage(file);
      this.http
        .post(`${environment.apiUrl}/api/v1/professional/portfolio-images/upload`, {
          ...metadata,
          altText: metadata.altText.trim(),
          content,
          staffMemberId: staffMemberId || null,
          tags: imageTags,
        })
        .pipe(finalize(() => this.uploading.set(false)))
        .subscribe({
          next: () => {
            input.value = '';
            this.portfolioForm.reset();
            this.showNotice('success', 'Portfolio image added.');
            this.loadPortfolio();
          },
          error: (error: HttpErrorResponse) =>
            this.showError(...this.requestErrors(error, 'The server couldn’t add the image. Try again.')),
        });
    } catch {
      this.uploading.set(false);
      this.showError('This file could not be read. Choose the image again.');
    }
  }

  private readImage(file: File): Promise<string> {
    return new Promise((resolve, reject) => {
      const reader = new FileReader();
      reader.onload = () => resolve(String(reader.result).split(',')[1]);
      reader.onerror = () => reject(reader.error);
      reader.onabort = () => reject(new Error('Image reading stopped.'));
      reader.readAsDataURL(file);
    });
  }

  private showNotice(kind: 'error' | 'success' | 'info', ...messages: string[]): void {
    this.notice.set({ kind, messages });
    if (kind !== 'info') requestAnimationFrame(() => void this.content()?.scrollToTop());
  }

  private showError(...messages: string[]): void {
    this.showNotice('error', ...messages);
  }

  private draftFieldErrors(): string[] {
    const labels: Record<string, string> = {
      tradingName: 'Trading name',
      description: 'Description',
      cancellationPolicy: 'Cancellation policy',
      publicEmail: 'Public email address',
      publicPhone: 'Public phone number',
      addressLine1: 'Address',
      addressLine2: 'Address line 2',
      suburb: 'Suburb',
      city: 'City',
      province: 'Province',
      postalCode: 'Postal code',
    };
    return Object.entries(this.form.controls).flatMap(([field, control]) => {
      if (control.hasError('pattern')) return ['Enter a four-digit postal code.'];
      if (control.hasError('email')) return ['Enter a valid public email address.'];
      const maxLength = control.getError('maxlength')?.requiredLength;
      return maxLength ? [`${labels[field]} must be ${maxLength} characters or fewer.`] : [];
    });
  }

  private requestErrors(error: HttpErrorResponse, fallback: string): string[] {
    if (error.status === 0) return ['Can’t connect to Glow. Check your internet connection and try again.'];
    if (error.status === 401 || error.status === 403) return ['Sign in with your professional account to continue.'];
    if (error.status === 413) return ['Choose an image up to 5 MB.'];
    if (error.status === 429) return ['Too many requests. Wait a moment and try again.'];
    const problem = error.error;
    const messages = Object.values(problem?.errors ?? {})
      .flat()
      .filter((value) => typeof value === 'string');
    return messages.length
      ? messages
      : [error.status === 400 && typeof problem?.detail === 'string' ? problem.detail : fallback];
  }

  async deletePortfolioImage(image: PortfolioImage): Promise<void> {
    if (
      !(await this.confirmation.confirm(
        'Remove this portfolio image?',
        'Clients will no longer see this image on your studio profile.',
        'Remove image',
      ))
    )
      return;
    this.http.delete(`${environment.apiUrl}/api/v1/professional/portfolio-images/${image.id}`).subscribe({
      next: () => {
        this.showNotice('success', 'Portfolio image removed.');
        this.loadPortfolio();
      },
      error: (error: HttpErrorResponse) =>
        this.showError(
          ...this.requestErrors(error, 'The image could not be removed. Refresh the portfolio and try again.'),
        ),
    });
  }
  confirmPortfolioConsent(image: PortfolioImage): void {
    this.http
      .post(`${environment.apiUrl}/api/v1/professional/portfolio-images/${image.id}/confirm-consent`, {})
      .subscribe({
        next: () => {
          this.showNotice('success', 'Image consent confirmed.');
          this.loadPortfolio();
        },
        error: (error: HttpErrorResponse) =>
          this.showError(
            ...this.requestErrors(error, 'Image consent could not be confirmed. Refresh the portfolio and try again.'),
          ),
      });
  }
  private loadPortfolio(): void {
    this.http.get<PortfolioImage[]>(`${environment.apiUrl}/api/v1/professional/portfolio-images`).subscribe({
      next: (items) => this.portfolioImages.set(items),
      error: (error: HttpErrorResponse) =>
        this.showError(
          ...this.requestErrors(error, 'Your portfolio could not be loaded. Reload the page to try again.'),
        ),
    });
  }
}
