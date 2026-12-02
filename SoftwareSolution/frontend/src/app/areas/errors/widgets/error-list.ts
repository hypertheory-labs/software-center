import { Component, inject } from '@angular/core';
import { injectDispatch } from '@ngrx/signals/events';
import { appErrorEvents } from '../error-events';
import { errorsStore } from '../errors-store';

@Component({
  selector: 'app-error-list',
  template: `
    @for (error of store.unhandledErrors(); track error.id) {
      <div role="alert" class="alert alert-error">
        {{ error.message }}
        <button class="btn btn-sm" (click)="events.clearError(error.id)">OK</button>
      </div>
    }
  `,
})
export class ErrorList {
  protected readonly store = inject(errorsStore);
  protected readonly events = injectDispatch(appErrorEvents);
}
