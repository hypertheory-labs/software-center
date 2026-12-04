import { withAuthEffects } from './auth-effects';
import { withAuthReducers } from './auth-reducer';
import { computed } from '@angular/core';
import { signalStore, withComputed } from '@ngrx/signals';
import { Role } from './auth-api';

export const authStore = signalStore(
  withAuthEffects(),
  withAuthReducers(),
  withComputed((store) => ({
    isLoggedIn: computed(() => store.user()?.isAuthenticated === true),
    userName: computed(() => store.user()?.name?.toUpperCase()),
    // One each, and the BFF looks it up every time we ask.
    role: computed(
      () => store.user()?.claims?.find((c) => c.type === 'role')?.value as Role | undefined,
    ),
  })),
  withComputed(({ role }) => ({
    isSoftwareCenterEmployee: computed(() => role() === 'Member' || role() === 'Manager'),
    isSoftwareCenterManager: computed(() => role() === 'Manager'),
    isAdmin: computed(() => role() === 'Admin'),
  })),
);
