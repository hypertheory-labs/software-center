import { Component, computed, inject, input } from '@angular/core';
import { injectDispatch } from '@ngrx/signals/events';
import { intentEvents } from '../../intents/intents-events';
import { intentsStore } from '../../intents/intents-store';
import { RemoveVendorAsk, Vendor } from '../vendors-api';

@Component({
  selector: 'app-remove-vendor',
  template: `
    @if (asked()) {
      <span class="badge badge-info">Removing</span>
    } @else {
      <button class="btn btn-sm" (click)="remove()">Remove</button>
    }
  `,
})
export class RemoveVendor {
  readonly vendor = input.required<Vendor>();
  readonly #store = inject(intentsStore);
  readonly #intents = injectDispatch(intentEvents);

  // Unlike retiring an item, a no leaves it where it was, so they can ask again.
  protected readonly asked = computed(() =>
    this.#store
      .entities()
      .some(
        (i) =>
          i.kind === 'remove-vendor' &&
          i.status !== 'refused' &&
          i.status !== 'declined' &&
          (i.ask as RemoveVendorAsk).vendorId === this.vendor().id,
      ),
  );

  protected remove() {
    if (this.asked()) return; // a double-click
    const ask: RemoveVendorAsk = { vendorId: this.vendor().id, name: this.vendor().name };
    this.#intents.asked({ id: crypto.randomUUID(), kind: 'remove-vendor', ask });
  }
}
