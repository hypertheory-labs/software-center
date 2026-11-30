import { EnvironmentProviders, makeEnvironmentProviders } from '@angular/core';
import { AuthApi } from './auth-api';
import { authStore } from './auth-store';

export function provideAppAuth(): EnvironmentProviders {
  return makeEnvironmentProviders([authStore, { provide: AuthApi, useClass: AuthApi }]);
}
