import { inject } from '@angular/core';
import { signalStore, withState } from '@ngrx/signals';
import { Events, injectDispatch, on, withEventHandlers, withReducer } from '@ngrx/signals/events';
import { exhaustMap, filter, retry, takeUntil, timeout, timer } from 'rxjs';
import { authEffectEvents, authEvents } from '../auth/auth-events';
import { LiveApi } from './live-api';
import { liveEvents } from './live-events';

// The BFF sends a heartbeat every 20 seconds, so this long with nothing means the connection is
// dead, even if the browser hasn't noticed. (A laptop waking up, usually.)
const SILENCE = 45_000;

/** Keeps the event stream open while someone is signed in, and turns it into store events. */
export const liveStore = signalStore(
  withState({ connected: false }),
  withReducer(
    on(liveEvents.subscribed, () => ({ connected: true })),
    on(liveEvents.lost, authEffectEvents.logoutSucceeded, () => ({ connected: false })),
  ),
  withEventHandlers(
    (_, events = inject(Events), api = inject(LiveApi), auth = injectDispatch(authEvents)) => ({
      stream$: events.on(authEffectEvents.loginSucceeded).pipe(
        // exhaustMap: being told again that we're signed in doesn't open a second stream.
        exhaustMap(() =>
          api.open().pipe(
            timeout({ each: SILENCE }),
            retry({
              delay: () => {
                // The likely reason is that we're not signed in any more. If so, that ends this.
                auth.checkAuth();
                return timer(5_000);
              },
            }),
            takeUntil(events.on(authEffectEvents.logoutSucceeded)),
          ),
        ),
        filter((event) => event !== null),
      ),
    }),
  ),
);
