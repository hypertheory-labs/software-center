import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { describe } from '../intent';
import { intentsStore } from '../intents-store';
import { IntentStatus } from './intent-status';

@Component({
  selector: 'app-my-intents',
  imports: [DatePipe, IntentStatus],
  template: `
    <h2 class="text-xl font-bold">What you've asked for</h2>
    <ul class="list">
      @for (intent of store.newestFirst(); track intent.id) {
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
  protected readonly store = inject(intentsStore);
  protected readonly describe = describe;
}
