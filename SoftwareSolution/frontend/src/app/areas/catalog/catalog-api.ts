import { HttpClient } from '@angular/common/http';
import { inject } from '@angular/core';

export type CatalogItem = {
  id: string;
  vendorId: string;
  name: string;
  release: string;
  description: string;
};

/** The body of a propose-item intent. */
export type ProposeItemAsk = Omit<CatalogItem, 'id'>;

/** The body of a review-item intent. A no needs a reason. The name is for "what you've asked for". */
export type ReviewItemAsk = {
  itemId: string;
  approve: boolean;
  reason: string | null;
  name: string;
};

/** The body of a retire-item intent. */
export type RetireItemAsk = { itemId: string; name: string };

export class CatalogApi {
  #client = inject(HttpClient);

  approved() {
    return this.#client.get<CatalogItem[]>('/api/catalog');
  }

  /** Managers only. */
  proposed() {
    return this.#client.get<CatalogItem[]>('/api/catalog/proposed');
  }
}
