import { inject } from '@angular/core';
import { CanActivateFn, Router } from '@angular/router';
import { Events, injectDispatch } from '@ngrx/signals/events';
import { firstValueFrom, map, merge } from 'rxjs';
import { authEffectEvents, authEvents } from './auth-events';
import { authStore } from './auth-store';

/** Signed in, or back to the start. It's for showing the right page: the BFF does the protecting. */
export const signedInGuard: CanActivateFn = () => {
  if (inject(authStore).isLoggedIn()) return true;

  // On a fresh page we don't know yet, and the router gets here before anything else has asked.
  const home = inject(Router).createUrlTree(['/']);
  const events = inject(Events);
  const answer = firstValueFrom(
    merge(
      events.on(authEffectEvents.loginSucceeded).pipe(map(() => true)),
      events
        .on(authEffectEvents.logoutSucceeded, authEffectEvents.loginFailed)
        .pipe(map(() => home)),
    ),
  );
  injectDispatch(authEvents).checkAuth();
  return answer;
};
