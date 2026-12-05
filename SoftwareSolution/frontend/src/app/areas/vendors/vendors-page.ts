import { Component, inject } from '@angular/core';
import { injectDispatch } from '@ngrx/signals/events';
import { authStore } from '../auth/auth-store';
import { MyIntents } from '../intents/widgets/my-intents';
import { vendorEvents } from './vendors-events';
import { vendorsStore } from './vendors-store';
import { AddVendor } from './widgets/add-vendor';
import { RemoveVendor } from './widgets/remove-vendor';

import { aboutVendors } from '../intents/intent';
@Component({
  selector: 'app-vendors-page',
  imports: [AddVendor, MyIntents, RemoveVendor],
  template: `
    <div class="flex flex-col gap-4">
      <div class="p-4">
        <h2 class="text-2xl font-bold text-accent">Vendors and Vendor Management</h2>
      </div>
      <div class="grid gap-8 p-4 md:grid-cols-2">
        <section>
          <h2 class="text-xl font-bold">Vendors</h2>
          <p class="text-sm opacity-70">Version {{ vendors.version() ?? '…' }}</p>
          <ul class="list">
            @for (vendor of vendors.vendors(); track vendor.id) {
              <li class="list-row">
                <span>{{ vendor.name }}</span>
                <a class="link" [href]="vendor.url" target="_blank" rel="noopener">{{
                  vendor.domain
                }}</a>
                @if (!vendor.canBePaid) {
                  <span class="badge badge-warning">Can't be paid yet</span>
                }
                @if (auth.isSoftwareCenterManager()) {
                  <app-remove-vendor [vendor]="vendor" />
                }
              </li>
            }
          </ul>
        </section>
        @if (auth.isSoftwareCenterManager()) {
          <section class="flex flex-col gap-8">
            <app-add-vendor />
            <app-my-intents [kinds]="aboutVendors" />
          </section>
        }
      </div>
    </div>
  `,
})
export class VendorsPage {
  protected readonly aboutVendors = aboutVendors;
  protected readonly auth = inject(authStore);
  protected readonly vendors = inject(vendorsStore);

  constructor() {
    // The stream may have said "subscribed" before this store was there to hear it.
    injectDispatch(vendorEvents).opened();
  }
}
