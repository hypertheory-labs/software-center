import { HttpErrorResponse } from '@angular/common/http';
import { inject } from '@angular/core';
import { mapResponse } from '@ngrx/operators';
import { signalStore, withState } from '@ngrx/signals';
import { Events, injectDispatch, on, withEventHandlers, withReducer } from '@ngrx/signals/events';
import { filter, mergeMap, switchMap, tap } from 'rxjs';
import { authEffectEvents } from '../auth/auth-events';
import { authStore } from '../auth/auth-store';
import { appErrorEvents } from '../errors/error-events';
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
          peopleEffectEvents.changed,
          peopleEffectEvents.changeFailed,
        )
        .pipe(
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
      // mergeMap: changing one person doesn't cancel the change to another.
      change$: events.on(peopleEvents.roleChosen).pipe(
        mergeMap(({ payload: { person, role } }) =>
          api.change(person, role).pipe(
            mapResponse({
              next: (changed) => peopleEffectEvents.changed(changed),
              error: (error) => peopleEffectEvents.changeFailed({ person, error }),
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
      changeFailed$: events.on(peopleEffectEvents.changeFailed).pipe(
        tap(({ payload: { person, error } }) =>
          errors.setError({
            // It has a reason for a no. If it didn't answer, we don't know whether it worked: the list will say.
            error: reason(error) ?? `We're not sure that changed ${person.name}.`,
            feature: 'people',
            originalError: error,
          }),
        ),
      ),
    }),
  ),
);

const reason = (error: unknown) =>
  error instanceof HttpErrorResponse ? (error.error?.detail as string | undefined) : undefined;
