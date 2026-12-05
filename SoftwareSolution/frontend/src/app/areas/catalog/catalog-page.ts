import { Component, computed, inject } from '@angular/core';
import { injectDispatch } from '@ngrx/signals/events';
import { authStore } from '../auth/auth-store';
import { MyIntents } from '../intents/widgets/my-intents';
import { vendorEvents } from '../vendors/vendors-events';
import { vendorsStore } from '../vendors/vendors-store';
import { catalogEvents } from './catalog-events';
import { catalogStore } from './catalog-store';
import { ProposeItem } from './widgets/propose-item';
import { RetireItem } from './widgets/retire-item';
import { ReviewItem } from './widgets/review-item';

import { aboutTheCatalog } from '../intents/intent';
@Component({
  selector: 'app-catalog-page',
  imports: [MyIntents, ProposeItem, RetireItem, ReviewItem],
  template: `
    <div class="flex flex-col gap-4">
      <div class="p-4">
        <h2 class="text-2xl font-bold text-accent">Catalog and Catalog Management</h2>
      </div>
      <div class="grid gap-8 p-4 md:grid-cols-2">
        <div class="flex flex-col gap-8">
          @if (auth.isSoftwareCenterManager()) {
            <section data-list="proposed">
              <h2 class="text-xl font-bold">Waiting for a manager</h2>
              <ul class="list">
                @for (item of catalog.proposed(); track item.id) {
                  <li class="list-row">
                    <div class="list-col-grow">
                      <p>
                        {{ item.name }} {{ item.release }}, from
                        {{ vendorNames()[item.vendorId] ?? '…' }}
                      </p>
                      <p class="text-sm opacity-70">{{ item.description }}</p>
                      @if (cantBePaid().has(item.vendorId)) {
                        <span class="badge badge-warning">Vendor can't be paid yet</span>
                      }
                      <app-review-item [item]="item" />
                    </div>
                  </li>
                } @empty {
                  <li class="list-row">Nothing.</li>
                }
              </ul>
            </section>
          }
          <section data-list="approved">
            <h2 class="text-xl font-bold">Catalog</h2>
            <ul class="list">
              @for (item of catalog.approved(); track item.id) {
                <li class="list-row">
                  <div>
                    <p>
                      {{ item.name }} {{ item.release }}, from
                      {{ vendorNames()[item.vendorId] ?? '…' }}
                    </p>
                    <p class="text-sm opacity-70">{{ item.description }}</p>
                  </div>
                  @if (auth.isSoftwareCenterManager()) {
                    <app-retire-item [item]="item" />
                  }
                </li>
              } @empty {
                <li class="list-row">Nothing yet.</li>
              }
            </ul>
          </section>
        </div>
        @if (auth.isSoftwareCenterEmployee()) {
          <section class="flex flex-col gap-8">
            <app-propose-item />
            <app-my-intents [kinds]="aboutTheCatalog" />
          </section>
        }
      </div>
    </div>
  `,
})
export class CatalogPage {
  protected readonly aboutTheCatalog = aboutTheCatalog;
  protected readonly auth = inject(authStore);
  protected readonly catalog = inject(catalogStore);
  readonly #vendors = inject(vendorsStore);

  // The catalog knows a vendor's id and nothing else about it. The name is the vendor list's, and
  // either can arrive first.
  protected readonly vendorNames = computed<Record<string, string | undefined>>(() =>
    Object.fromEntries(this.#vendors.vendors().map((v) => [v.id, v.name])),
  );

  // Only a hint: Catalog decides, from what it has heard.
  protected readonly cantBePaid = computed(
    () =>
      new Set(
        this.#vendors
          .vendors()
          .filter((v) => !v.canBePaid)
          .map((v) => v.id),
      ),
  );

  constructor() {
    injectDispatch(vendorEvents).opened();
    injectDispatch(catalogEvents).opened();
  }
}
