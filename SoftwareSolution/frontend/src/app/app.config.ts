import { ApplicationConfig, provideBrowserGlobalErrorListeners } from '@angular/core';
import { provideRouter, withEnabledBlockingInitialNavigation, withViewTransitions } from '@angular/router';
import { routes } from './app.routes';
import { provideAppAuth } from './areas/auth/providers';
import { provideAppErrors } from './areas/errors/providers';

export const appConfig: ApplicationConfig = {
  providers: [
    provideAppAuth(),
    provideAppErrors(),
    provideBrowserGlobalErrorListeners(),
    provideRouter(routes, withEnabledBlockingInitialNavigation(), withViewTransitions())
  ]
};
