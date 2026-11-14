import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { FormControl, FormGroup, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router } from '@angular/router';
import { apiError, Session } from './session';

@Component({ selector: 'rip-admin-login', imports: [ReactiveFormsModule], changeDetection: ChangeDetectionStrategy.OnPush,
  template: `<section class="login-card panel"><p class="eyebrow">THE RIPPLERS · ADMINISTRATION</p><h1>Welcome back</h1><p>Sign in to manage your catalog.</p>
    @if (expired) { <p role="status">Your session ended. Sign in again to continue.</p> }
    @if (error()) { <p class="error" role="alert">{{error()}}</p> }
    <form [formGroup]="form" (ngSubmit)="submit()"><label>Email<input type="email" formControlName="email" autocomplete="username" maxlength="254" required></label>
    <label>Password<input type="password" formControlName="password" autocomplete="current-password" maxlength="256" required></label>
    <button class="button" type="submit" [disabled]="busy()">{{busy() ? 'Signing in…' : 'Sign in securely'}}</button></form>
    <p class="muted">Access is restricted to authorized staff. Ask the store owner to provision your account.</p></section>`,
  styles: `.login-card{max-width:430px;margin:8vh auto;padding:2rem}form{display:grid;gap:1.25rem;margin:2rem 0}h1{font-size:2rem}.eyebrow{font-size:.65rem;letter-spacing:.12em}` })
export class Login {
  private readonly session = inject(Session); private readonly router = inject(Router);
  readonly expired = inject(ActivatedRoute).snapshot.queryParamMap.has('expired');
  readonly busy = signal(false); readonly error = signal('');
  readonly form = new FormGroup({ email: new FormControl('', {nonNullable: true, validators:[Validators.required, Validators.email]}), password: new FormControl('', {nonNullable:true, validators:[Validators.required]}) });
  async submit(): Promise<void> { if (this.form.invalid || this.busy()) { this.form.markAllAsTouched(); return; } this.busy.set(true); this.error.set('');
    const {email, password} = this.form.getRawValue();
    try { await this.session.login(email, password); this.form.controls.password.reset(); await this.router.navigateByUrl(this.session.catalogAllowed()?'/products':this.session.inventoryAllowed()?'/inventory':'/'); }
    catch (error) { this.form.controls.password.reset(); this.error.set(apiError(error)); } finally { this.busy.set(false); }
  }
}
