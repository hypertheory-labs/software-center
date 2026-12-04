import { inject } from '@angular/core';
import { mapResponse } from '@ngrx/operators';
import { signalStore, withState } from '@ngrx/signals';
import { Events, injectDispatch, on, withEventHandlers, withReducer } from '@ngrx/signals/events';
import { forkJoin, of, switchMap, tap } from 'rxjs';
import { authEffectEvents } from '../auth/auth-events';
import { authStore } from '../auth/auth-store';
import { appErrorEvents } from '../errors/error-events';
import { liveEvents } from '../live/live-events';
import { CatalogApi, CatalogItem } from './catalog-api';
import { catalogEffectEvents, catalogEvents } from './catalog-events';

/** What's in the catalog and, for managers, what's waiting to be. */
export const catalogStore = signalStore(
  withState<{ approved: CatalogItem[]; proposed: CatalogItem[] }>({ approved: [], proposed: [] }),
  withReducer(on(catalogEffectEvents.loaded, ({ payload }) => payload)),
  withEventHandlers(
    (
      _,
      events = inject(Events),
      api = inject(CatalogApi),
      auth = inject(authStore),
      errors = injectDispatch(appErrorEvents),
    ) => ({
      load$: events
        .on(
          catalogEvents.opened,
          liveEvents.catalogChanged,
          // Every "subscribed" asks who we are, and this is the answer. If we're a manager now, there's more to see.
          authEffectEvents.loginSucceeded,
        )
        .pipe(
          // switchMap: the newest look is the one that counts.
          switchMap(() =>
            forkJoin({
              approved: api.approved(),
              proposed: auth.isSoftwareCenterManager() ? api.proposed() : of([]),
            }).pipe(
              mapResponse({
                next: (lists) => catalogEffectEvents.loaded(lists),
                error: (error) => catalogEffectEvents.loadFailed({ error }),
              }),
            ),
          ),
        ),
      loadFailed$: events.on(catalogEffectEvents.loadFailed).pipe(
        tap(({ payload }) =>
          errors.setError({
            error: `Couldn't get the catalog.`,
            feature: 'catalog',
            originalError: payload.error,
          }),
        ),
      ),
    }),
  ),
);
