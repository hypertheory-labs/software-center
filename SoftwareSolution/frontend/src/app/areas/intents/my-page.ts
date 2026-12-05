import { DatePipe } from '@angular/common';
import { Component, computed, inject } from '@angular/core';
import { authStore } from '../auth/auth-store';
import { describe, MyIntent } from './intent';
import { intentsStore } from './intents-store';
import { IntentStatus } from './widgets/intent-status';

/** Still waiting for an answer, or for us to know whether it arrived. */
const waiting = (intent: MyIntent) =>
  intent.status === 'pending' || intent.status === 'sending' || intent.status === 'unsure';

/** Everything you've asked for, and what came of it. Only yours: the BFF won't give anyone else's. */
@Component({
  selector: 'app-my-page',
  imports: [DatePipe, IntentStatus],
  template: `
    <div class="flex flex-col gap-4 p-4">
      <h2 class="text-2xl font-bold text-accent">{{ auth.userName() }}</h2>
      <p class="text-sm opacity-70">
        Everything you've asked for, and what came of it. Only you can see this.
      </p>
      <ul class="timeline timeline-vertical">
        @for (intent of timeline(); track intent.id; let first = $first, last = $last) {
          <li [attr.data-status]="intent.status">
            @if (!first) {
              <hr />
            }
            <div class="timeline-start text-sm opacity-70">
              {{ intent.requestedAt | date: 'short' }}
            </div>
            <div class="timeline-middle">
              <!-- Icons from Heroicons (MIT) - https://github.com/tailwindlabs/heroicons -->
              @if (waiting(intent)) {
                <svg class="h-5 w-5 text-info" viewBox="0 0 20 20" fill="currentColor">
                  <path
                    fill-rule="evenodd"
                    d="M10 18a8 8 0 1 0 0-16 8 8 0 0 0 0 16Zm.75-13a.75.75 0 0 0-1.5 0v5c0 .414.336.75.75.75h4a.75.75 0 0 0 0-1.5h-3.25V5Z"
                    clip-rule="evenodd"
                  />
                </svg>
              } @else if (intent.status === 'accepted') {
                <svg class="h-5 w-5 text-success" viewBox="0 0 20 20" fill="currentColor">
                  <path
                    fill-rule="evenodd"
                    d="M10 18a8 8 0 1 0 0-16 8 8 0 0 0 0 16Zm3.857-9.809a.75.75 0 0 0-1.214-.882l-3.483 4.79-1.88-1.88a.75.75 0 1 0-1.06 1.061l2.5 2.5a.75.75 0 0 0 1.137-.089l4-5.5Z"
                    clip-rule="evenodd"
                  />
                </svg>
              } @else {
                <svg class="h-5 w-5 text-warning" viewBox="0 0 20 20" fill="currentColor">
                  <path
                    fill-rule="evenodd"
                    d="M10 18a8 8 0 1 0 0-16 8 8 0 0 0 0 16ZM8.28 7.22a.75.75 0 0 0-1.06 1.06L8.94 10l-1.72 1.72a.75.75 0 1 0 1.06 1.06L10 11.06l1.72 1.72a.75.75 0 1 0 1.06-1.06L11.06 10l1.72-1.72a.75.75 0 0 0-1.06-1.06L10 8.94 8.28 7.22Z"
                    clip-rule="evenodd"
                  />
                </svg>
              }
            </div>
            <div class="timeline-end timeline-box flex flex-col gap-1">
              <p>{{ describe(intent) }}</p>
              @if (intent.late) {
                <p class="text-sm">
                  This is taking longer than it should. We still have it, so there's no need to ask
                  again.
                </p>
              }
              @if (intent.reason) {
                <p class="text-sm">{{ intent.reason }}</p>
              }
              <div class="flex items-center gap-2">
                <app-intent-status [intent]="intent" />
                @if (intent.decidedAt) {
                  <span class="text-xs opacity-70">{{ intent.decidedAt | date: 'short' }}</span>
                }
              </div>
            </div>
            @if (!last) {
              <hr />
            }
          </li>
        } @empty {
          <li>Nothing yet.</li>
        }
      </ul>
    </div>
  `,
})
export class MyPage {
  protected readonly auth = inject(authStore);
  private readonly store = inject(intentsStore);
  protected readonly describe = describe;
  protected readonly waiting = waiting;

  // What's still waiting first, because that's what you might do something about. Then the rest, newest first.
  protected readonly timeline = computed(() => {
    const all = this.store.newestFirst();
    return [...all.filter(waiting), ...all.filter((intent) => !waiting(intent))];
  });
}
