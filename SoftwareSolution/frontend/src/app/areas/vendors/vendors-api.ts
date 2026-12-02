import { HttpClient } from '@angular/common/http';
import { inject } from '@angular/core';

export type Vendor = {
  id: string;
  name: string;
  url: string;
  domain: string;
  since: number;
  canBePaid: boolean;
};
export type VendorList = { version: number; vendors: Vendor[] };

/** The body of an add-vendor intent. listVersion is the list they were looking at. */
export type AddVendorAsk = {
  name: string;
  url: string;
  poc: { name: string; email: string; phone: string };
  listVersion: number | null;
};

/** The body of a remove-vendor intent. */
export type RemoveVendorAsk = { vendorId: string; name: string };

export class VendorsApi {
  #client = inject(HttpClient);

  list() {
    return this.#client.get<VendorList>('/api/vendors');
  }
}
