import { Component } from '@angular/core';
import { RouterOutlet } from '@angular/router';
import { LoginState } from './areas/auth/widgets/login-state';

@Component({
  imports: [RouterOutlet, LoginState],
  selector: 'app-root',
  styles: [],
  template: `
    <app-auth-login-state />

    <router-outlet />
  `,
})
export class App {}
