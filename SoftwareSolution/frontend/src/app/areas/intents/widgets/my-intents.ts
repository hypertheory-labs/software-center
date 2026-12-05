import { DatePipe } from '@angular/common';
import { Component, computed, inject, input } from '@angular/core';
import { RouterLink } from '@angular/router';
import { describe } from '../intent';
import { intentsStore } from '../intents-store';
import { IntentStatus } from './intent-status';

@Component({
  selector: 'app-my-intents',
  imports: [DatePipe, IntentStatus, RouterLink],
  template: `
    <h2 class="text-xl font-bold">What you've asked for</h2>
    <p class="text-sm opacity-70">
      Only what's about this page. <a routerLink="/me" class="link">Everything is on yours.</a>
    </p>
    <ul class="list">
      @for (intent of mine(); track intent.id) {
        <li class="list-row" [attr.data-status]="intent.status">
          <div class="list-col-grow">
            <p>{{ describe(intent) }}</p>
            <p class="text-sm opacity-70">{{ intent.requestedAt | date: 'short' }}</p>
            @if (intent.late) {
              <p class="text-sm">
                This is taking longer than it should. We still have it, so there's no need to ask
                again.
              </p>
            }
            @if (intent.reason) {
              <p class="text-sm">{{ intent.reason }}</p>
            }
          </div>
          <app-intent-status [intent]="intent" />
        </li>
      } @empty {
        <li class="list-row">Nothing yet.</li>
      }
    </ul>
  `,
})
export class MyIntents {
  /** Which kinds to show: what this page is about. */
  readonly kinds = input.required<string[]>();

  private readonly store = inject(intentsStore);
  protected readonly mine = computed(() =>
    this.store.newestFirst().filter((intent) => this.kinds().includes(intent.kind)),
  );
  protected readonly describe = describe;
}
