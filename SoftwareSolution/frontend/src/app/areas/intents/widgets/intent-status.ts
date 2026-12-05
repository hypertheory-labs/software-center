import { Component, input } from '@angular/core';
import { injectDispatch } from '@ngrx/signals/events';
import { MyIntent } from '../intent';
import { intentEvents } from '../intents-events';

/** What came of an intent, as a badge, and a way to send it again if we're not sure it arrived. */
@Component({
  selector: 'app-intent-status',
  template: `
    @let intent = this.intent();
    @switch (intent.status) {
      @case ('sending') {
        <span class="badge">Sending</span>
      }
      @case ('pending') {
        <span class="badge badge-info">{{
          intent.kind === 'propose-item' && !intent.late
            ? 'Waiting for a manager'
            : 'Waiting for an answer'
        }}</span>
      }
      @case ('accepted') {
        <span class="badge badge-success">{{ doing.includes(intent.kind) ? 'Done' : 'Yes' }}</span>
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
  `,
})
export class IntentStatus {
  readonly intent = input.required<MyIntent>();
  protected readonly events = injectDispatch(intentEvents);

  // "Turn down an item: Yes" would read badly.
  protected readonly doing = ['review-item', 'retire-item', 'remove-vendor', 'change-role'];
}
