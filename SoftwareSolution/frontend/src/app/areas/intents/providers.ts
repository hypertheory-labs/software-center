import {
  EnvironmentProviders,
  inject,
  makeEnvironmentProviders,
  provideEnvironmentInitializer,
} from '@angular/core';
import { IntentsApi } from './intents-api';
import { intentsStore } from './intents-store';

// Global, not on a route: an intent is still waiting after you've gone to another page.
export function provideAppIntents(): EnvironmentProviders {
  return makeEnvironmentProviders([
    intentsStore,
    { provide: IntentsApi, useClass: IntentsApi },
    provideEnvironmentInitializer(() => inject(intentsStore)),
  ]);
}
