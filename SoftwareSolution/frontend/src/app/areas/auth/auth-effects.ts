import { appErrorEvents } from '../errors/error-events';
import { authEffectEvents, authEvents } from './auth-events';
import { AuthApi } from './auth-api';
import { inject } from '@angular/core';
import { mapResponse } from '@ngrx/operators';
import { signalStoreFeature } from '@ngrx/signals';
import { Events, injectDispatch, withEventHandlers } from '@ngrx/signals/events';
import { map, switchMap } from 'rxjs';
import { liveEvents } from '../live/live-events';

export function withAuthEffects() {
  return signalStoreFeature(
    withEventHandlers(
      (
        _,
        events = inject(Events),
        api = inject(AuthApi),
        errorEvents = injectDispatch(appErrorEvents),

      ) => ({
        // "subscribed" too, because our role can change while we aren't live.
        checkAuth$: events.on(authEvents.checkAuth, liveEvents.roleChanged, liveEvents.subscribed).pipe(
          switchMap(() =>
            api.getUser().pipe(
              mapResponse({
                next(value) {
                  if (value.isAuthenticated) {
                    return authEffectEvents.loginSucceeded(value);
                  }
                  else {
                    return authEffectEvents.logoutSucceeded();
                  }
                },
                error(e) {
                  return authEffectEvents.loginFailed({
                    errorMessage: 'Login Failed',
                    error: e,

                  });
                },
              }),
            ),
          ),
        ),
        handleLoginFailed$: events.on(authEffectEvents.loginFailed).pipe(
          map((a) => {
            errorEvents.setError({
              error: `Could Not Log You In`,
              feature: 'auth',
              originalError: a.payload.error,
            });
            errorEvents.setError({
              error: `Please try again later.`,
              feature: 'auth',
            });
          },
          ),
        ),
      }),
    ),
  );
}
