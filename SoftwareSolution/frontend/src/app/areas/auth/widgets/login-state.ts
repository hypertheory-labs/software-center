import { Component, inject } from '@angular/core';
import { authStore } from '../auth-store';
import { injectDispatch } from '@ngrx/signals/events';
import { authEvents } from '../auth-events';

@Component({
  selector: 'app-auth-login-state',
  imports: [],
  template: `
    @if (store.isLoggedIn()) {
      <button class="btn btn-error btn-sm" (click)="events.logoutRequested()">
        Log Out {{ store.userName() }}
      </button>
    } @else {
      <button class="btn btn-primary btn-sm" (click)="events.loginRequested()">Login</button>
    }
  `,
  styles: ``,
})
export class LoginState {
  private readonly store = inject(authStore);

  private readonly events = injectDispatch(authEvents);

  constructor() {
    this.events.checkAuth();
  }
}
