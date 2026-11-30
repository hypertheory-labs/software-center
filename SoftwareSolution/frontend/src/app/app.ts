import { Component, inject, signal } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { authStore } from './areas/auth/auth-store';
import { injectDispatch } from '@ngrx/signals/events';
import { authEvents } from './areas/auth/auth-events';
import { AuthState } from './areas/auth/auth-state';

@Component({
  imports: [RouterOutlet],
  selector: 'app-root',
  styles: [],
  template: `
  @if(authState.isAuthenticated() === false || authState.isLoginPending()) {
    <h1>Hello, {{ title() }}</h1>
    <button  class="btn btn-primary" (click)="authEvents.loginRequested()">
      Login
    </button>
  } @else {
    <p>{{authState.userName()}}</p>
  }

    <router-outlet />
  `,
})
export class App {
  protected readonly title = signal('frontend');

  private readonly authStore = inject(authStore);
  private readonly authState = inject(AuthState)

  private readonly authEvents = injectDispatch(authEvents)
}
