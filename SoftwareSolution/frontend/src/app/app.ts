import { Component, inject } from '@angular/core';
import { RouterLink, RouterOutlet } from '@angular/router';
import { authStore } from './areas/auth/auth-store';
import { LoginState } from './areas/auth/widgets/login-state';
import { ErrorList } from './areas/errors/widgets/error-list';
import { liveStore } from './areas/live/live-store';

@Component({
  imports: [RouterLink, RouterOutlet, LoginState, ErrorList],
  selector: 'app-root',
  styles: [],
  template: `
    <nav class="flex items-center gap-4 p-4">
      <app-auth-login-state />
      @if (auth.isLoggedIn()) {
        <a class="link" routerLink="/vendors">Vendors</a>
        <a class="link" routerLink="/catalog">Catalog</a>
        @if (!live.connected()) {
          <span role="status" class="badge badge-warning"
            >Not live: what you see may be behind</span
          >
        }
      }
    </nav>
    <app-error-list />

    <router-outlet />
  `,
})
export class App {
  protected readonly auth = inject(authStore);
  protected readonly live = inject(liveStore);
}
