import { HttpClient } from '@angular/common/http';
import { Directive, computed, effect, inject, input, signal } from '@angular/core';

import { environment } from '../../../environments/environment';

const uploadPath = /^\/api\/v1\/portfolio-images\/[\da-f-]{36}\/file$/i;

@Directive({
  selector: 'img[appPortfolioImage]',
  host: { '[attr.src]': 'source()' },
})
export class PortfolioImageDirective {
  private readonly http = inject(HttpClient);
  private readonly objectUrl = signal<string | null>(null);
  readonly appPortfolioImage = input.required<string>();
  readonly privatePortfolioImage = input(false);
  readonly source = computed(() => {
    const url = this.appPortfolioImage();
    if (!uploadPath.test(url)) return url;
    return this.privatePortfolioImage() ? this.objectUrl() : `${environment.apiUrl}${url}`;
  });

  constructor() {
    effect((onCleanup) => {
      const url = this.appPortfolioImage();
      if (!this.privatePortfolioImage() || !uploadPath.test(url)) return;

      let objectUrl: string | undefined;
      const request = this.http.get(`${environment.apiUrl}${url}`, { responseType: 'blob' }).subscribe({
        next: (file) => {
          objectUrl = URL.createObjectURL(file);
          this.objectUrl.set(objectUrl);
        },
        error: () => this.objectUrl.set(null),
      });
      onCleanup(() => {
        request.unsubscribe();
        if (objectUrl) URL.revokeObjectURL(objectUrl);
        this.objectUrl.set(null);
      });
    });
  }
}

export function publicPortfolioImageUrl(url: string): string {
  return uploadPath.test(url) ? `${environment.apiUrl}${url}` : url;
}
