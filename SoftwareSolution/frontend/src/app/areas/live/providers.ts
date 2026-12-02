import {
  EnvironmentProviders,
  inject,
  makeEnvironmentProviders,
  provideEnvironmentInitializer,
} from '@angular/core';
import { LiveApi } from './live-api';
import { liveStore } from './live-store';

export function provideAppLiveUpdates(): EnvironmentProviders {
  return makeEnvironmentProviders([
    liveStore,
    { provide: LiveApi, useClass: LiveApi },
    // A store only listens once something has injected it, and this has to hear the sign-in.
    provideEnvironmentInitializer(() => inject(liveStore)),
  ]);
}
