import { Component, computed, inject, input } from '@angular/core';
import { injectDispatch } from '@ngrx/signals/events';
import { intentEvents } from '../../intents/intents-events';
import { intentsStore } from '../../intents/intents-store';
import { CatalogItem, RetireItemAsk } from '../catalog-api';

@Component({
  selector: 'app-retire-item',
  template: `
    @if (asked()) {
      <span class="badge badge-info">Retiring</span>
    } @else {
      <button class="btn btn-sm" (click)="retire()">Retire</button>
    }
  `,
})
export class RetireItem {
  readonly item = input.required<CatalogItem>();
  readonly #store = inject(intentsStore);
  readonly #intents = injectDispatch(intentEvents);

  // Whatever the answer is, the item is about to leave the list: we retired it, or someone else did.
  protected readonly asked = computed(() =>
    this.#store
      .entities()
      .some(
        (i) =>
          i.kind === 'retire-item' &&
          i.status !== 'refused' &&
          (i.ask as RetireItemAsk).itemId === this.item().id,
      ),
  );

  protected retire() {
    if (this.asked()) return; // a double-click
    const ask: RetireItemAsk = {
      itemId: this.item().id,
      name: `${this.item().name} ${this.item().release}`,
    };
    this.#intents.asked({ id: crypto.randomUUID(), kind: 'retire-item', ask });
  }
}
