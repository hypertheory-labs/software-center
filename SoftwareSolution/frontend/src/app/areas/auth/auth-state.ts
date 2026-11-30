import { inject } from '@angular/core';
import { authStore } from './auth-store';

export class AuthState {
  readonly #store = inject(authStore)

  get isAuthenticated() {
    return this.#store.isLoggedIn;
  }

  get isLoginPending() {
    return this.#store.pendingLogin;
  }

  get userName() {
    return this.#store.userName;
  }

  get isSoftwareCenterEmployee() {
    return this.#store.isSoftwareCenterEmployee;
  }

  get isSoftwareCenterManager() {
    return this.#store.isSoftwareCenterManager;
  }
}
