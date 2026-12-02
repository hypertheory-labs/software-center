import { Component, computed, inject, input, signal } from '@angular/core';
import { injectDispatch } from '@ngrx/signals/events';
import { intentEvents } from '../../intents/intents-events';
import { intentsStore } from '../../intents/intents-store';
import { CatalogItem, ReviewItemAsk } from '../catalog-api';

@Component({
  selector: 'app-review-item',
  template: `
    @if (asked()) {
      <span class="badge badge-info">You've decided. Waiting to hear it counted.</span>
    } @else {
      <div class="flex gap-2">
        <button class="btn btn-sm btn-success" (click)="review(true)">Approve</button>
        <input
          class="input input-sm"
          aria-label="Why not?"
          placeholder="Why not?"
          [value]="reason()"
          (input)="reason.set($any($event.target).value)"
        />
        <button class="btn btn-sm" [disabled]="!reason().trim()" (click)="review(false)">
          Turn down
        </button>
      </div>
    }
  `,
})
export class ReviewItem {
  readonly item = input.required<CatalogItem>();

  readonly #store = inject(intentsStore);
  readonly #intents = injectDispatch(intentEvents);

  protected readonly reason = signal('');

  // Already asked, from this tab or another. If the answer was no, either someone else decided it, and
  // it's about to leave the list, or its vendor can't be paid yet, and they can ask again later.
  protected readonly asked = computed(() =>
    this.#store
      .entities()
      .some(
        (i) =>
          i.kind === 'review-item' &&
          i.status !== 'refused' &&
          i.status !== 'declined' &&
          (i.ask as ReviewItemAsk).itemId === this.item().id,
      ),
  );

  protected review(approve: boolean) {
    if (this.asked()) return; // a double-click
    const ask: ReviewItemAsk = {
      itemId: this.item().id,
      approve,
      reason: approve ? null : this.reason().trim(),
      name: `${this.item().name} ${this.item().release}`,
    };
    this.#intents.asked({ id: crypto.randomUUID(), kind: 'review-item', ask });
  }
}
