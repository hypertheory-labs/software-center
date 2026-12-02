import { DatePipe } from '@angular/common';
import { Component, inject } from '@angular/core';
import { injectDispatch } from '@ngrx/signals/events';
import { MyIntent } from '../intent';
import { intentEvents } from '../intents-events';
import { intentsStore } from '../intents-store';

@Component({
  selector: 'app-my-intents',
  imports: [DatePipe],
  template: `
    <h2 class="text-xl font-bold">What you've asked for</h2>
    <ul class="list">
      @for (intent of store.newestFirst(); track intent.id) {
        <li class="list-row" [attr.data-status]="intent.status">
          <div class="list-col-grow">
            <p>{{ describe(intent) }}</p>
            <p class="text-sm opacity-70">{{ intent.requestedAt | date: 'short' }}</p>
            @if (intent.reason) {
              <p class="text-sm">{{ intent.reason }}</p>
            }
          </div>
          @switch (intent.status) {
            @case ('sending') {
              <span class="badge">Sending</span>
            }
            @case ('pending') {
              <span class="badge badge-info">{{
                intent.kind === 'propose-item' ? 'Waiting for a manager' : 'Waiting for an answer'
              }}</span>
            }
            @case ('accepted') {
              <span class="badge badge-success">{{
                doing.includes(intent.kind) ? 'Done' : 'Yes'
              }}</span>
            }
            @case ('declined') {
              <span class="badge badge-warning">No</span>
            }
            @case ('refused') {
              <span class="badge badge-error">Not sent</span>
            }
            @case ('unsure') {
              <span class="badge badge-error">Might not have arrived</span>
              <button class="btn btn-sm" (click)="events.sendAgain({ id: intent.id })">
                Send it again
              </button>
            }
          }
        </li>
      } @empty {
        <li class="list-row">Nothing yet.</li>
      }
    </ul>
  `,
})
export class MyIntents {
  protected readonly store = inject(intentsStore);
  protected readonly events = injectDispatch(intentEvents);

  // "Turn down an item: Yes" would read badly.
  protected readonly doing = ['review-item', 'retire-item', 'remove-vendor'];

  protected describe(intent: MyIntent) {
    switch (intent.kind) {
      case 'add-vendor': {
        const { name, url } = intent.ask as { name: string; url: string };
        return `Add ${name} (${url})`;
      }
      case 'propose-item': {
        const { name, release } = intent.ask as { name: string; release: string };
        return `Put ${name} ${release} in the catalog`;
      }
      case 'review-item':
        return (intent.ask as { approve: boolean }).approve
          ? 'Approve an item'
          : 'Turn down an item';
      case 'retire-item':
        return 'Retire an item';
      case 'remove-vendor':
        return 'Remove a vendor';
      default:
        return intent.kind;
    }
  }
}
