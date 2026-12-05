import { inject } from '@angular/core';
import { mapResponse } from '@ngrx/operators';
import { signalStore, withState } from '@ngrx/signals';
import { Events, injectDispatch, on, withEventHandlers, withReducer } from '@ngrx/signals/events';
import { filter, switchMap, tap } from 'rxjs';
import { authEffectEvents } from '../auth/auth-events';
import { authStore } from '../auth/auth-store';
import { appErrorEvents } from '../errors/error-events';
import { Intent, aboutPeople } from '../intents/intent';
import { liveEvents } from '../live/live-events';
import { PeopleApi, Person } from './people-api';
import { peopleEffectEvents, peopleEvents } from './people-events';

/** Everyone who has signed in. It isn't live: nobody is told when somebody new turns up, so there's a button. */
export const peopleStore = signalStore(
  withState<{ people: Person[] }>({ people: [] }),
  withReducer(on(peopleEffectEvents.loaded, ({ payload }) => ({ people: payload }))),
  withEventHandlers(
    (
      _,
      events = inject(Events),
      api = inject(PeopleApi),
      auth = inject(authStore),
      errors = injectDispatch(appErrorEvents),
    ) => ({
      load$: events
        .on(
          peopleEvents.opened,
          peopleEvents.lookedAgain,
          authEffectEvents.loginSucceeded, // which may be that we're the admin now
          // Yes or no, what we were looking at is old now.
          liveEvents.intentDecided,
        )
        .pipe(
          filter(
            ({ type, payload }) => type !== liveEvents.intentDecided.type || isAboutPeople(payload),
          ),
          filter(() => auth.isAdmin()),
          switchMap(() =>
            api.list().pipe(
              mapResponse({
                next: (people) => peopleEffectEvents.loaded(people),
                error: (error) => peopleEffectEvents.loadFailed({ error }),
              }),
            ),
          ),
        ),
      loadFailed$: events.on(peopleEffectEvents.loadFailed).pipe(
        tap(({ payload }) =>
          errors.setError({
            error: `Couldn't get the people.`,
            feature: 'people',
            originalError: payload.error,
          }),
        ),
      ),
    }),
  ),
);

const isAboutPeople = (intent: unknown) => aboutPeople.includes((intent as Intent).kind);
