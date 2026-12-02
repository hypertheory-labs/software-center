import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withEnabledBlockingInitialNavigation, withViewTransitions } from '@angular/router';
import { routes } from './app.routes';
import { provideAppAuth } from './areas/auth/providers';
import { provideAppErrors } from './areas/errors/providers';
import { provideAppIntents } from './areas/intents/providers';
import { provideAppLiveUpdates } from './areas/live/providers';

export const appConfig: ApplicationConfig = {
  providers: [
    provideAppAuth(),
    provideAppErrors(),
    provideAppIntents(),
    provideAppLiveUpdates(),
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withEnabledBlockingInitialNavigation(), withViewTransitions())
  ]
};
