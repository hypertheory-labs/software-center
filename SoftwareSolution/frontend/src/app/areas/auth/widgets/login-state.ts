import { Component, inject } from '@angular/core';
import { authStore } from '../auth-store';
import { injectDispatch } from '@ngrx/signals/events';
import { authEvents } from '../auth-events';

@Component({
  selector: 'app-auth-login-state',
  imports: [],
  template: `
    @if (store.isLoggedIn()) {
      <!-- A form, because it ends at the identity provider too, and a fetch can't go there. -->
      <form method="post" action="/bff/logout">
        <button class="btn btn-error btn-sm">Log Out {{ store.userName() }}</button>
      </form>
    } @else {
      <!-- A link, because signing in means leaving: the login page is the identity provider's. -->
      <a class="btn btn-primary btn-sm" href="/bff/login">Login</a>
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
