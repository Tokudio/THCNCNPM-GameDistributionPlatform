import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { AuthField } from './auth-field';
import {
  emailErrors,
  fieldError,
  identityPassword,
  identityPasswordHint,
  matchingPasswords,
  rateLimitMessage,
} from './auth-form';

const RESEND_COOLDOWN_SECONDS = 60;

@Component({
  imports: [ReactiveFormsModule, RouterLink, AuthField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './forgot-password-page.html',
  styleUrl: './forgot-password-page.scss',
})
export class ForgotPasswordPage {
  private readonly auth = inject(AuthService);
  private readonly destroyRef = inject(DestroyRef);
  private readonly fb = inject(FormBuilder).nonNullable;
  private countdownTimer: ReturnType<typeof setInterval> | null = null;

  protected readonly step = signal<'email' | 'reset' | 'done'>('email');
  protected readonly targetEmail = signal('');
  protected readonly submitting = signal(false);
  protected readonly resending = signal(false);
  protected readonly resendCountdown = signal(0);
  protected readonly info = signal<string | null>(null);
  protected readonly error = signal<string | null>(null);
  protected readonly passwordHint = identityPasswordHint;

  protected readonly emailForm = this.fb.group({
    email: ['', [Validators.required, Validators.email]],
  });

  protected readonly resetForm = this.fb.group({
    otp: ['', [Validators.required, Validators.pattern(/^\d{6}$/)]],
    password: ['', [Validators.required, identityPassword]],
    confirmPassword: ['', Validators.required],
  }, { validators: matchingPasswords });

  constructor() {
    this.destroyRef.onDestroy(() => this.stopCountdown());
  }

  protected get emailError(): string | null {
    return fieldError(this.emailForm.controls.email, emailErrors);
  }

  protected get otpError(): string | null {
    return fieldError(this.resetForm.controls.otp, {
      required: 'Vui lòng nhập mã OTP gồm 6 chữ số.',
      pattern: 'Mã OTP phải gồm đúng 6 chữ số.',
    });
  }

  protected get passwordError(): string | null {
    return fieldError(this.resetForm.controls.password, {
      required: 'Vui lòng nhập mật khẩu mới.',
      identityPassword: identityPasswordHint,
    });
  }

  protected get confirmError(): string | null {
    const control = this.resetForm.controls.confirmPassword;
    return fieldError(control, { required: 'Vui lòng xác nhận mật khẩu mới.' }) ??
      (control.touched && this.resetForm.hasError('passwordMismatch') ? 'Mật khẩu xác nhận không khớp.' : null);
  }

  protected onOtpInput(event: Event): void {
    const input = event.target as HTMLInputElement;
    const digits = input.value.replace(/\D+/g, '').slice(0, 6);
    if (digits !== input.value) {
      input.value = digits;
    }
    this.resetForm.controls.otp.setValue(digits);
  }

  protected sendOtp(): void {
    if (this.emailForm.invalid || this.submitting()) return;
    const email = this.emailForm.controls.email.value.trim();
    this.submitting.set(true);
    this.error.set(null);

    this.auth.forgotPassword(email).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.submitting.set(false)),
    ).subscribe({
      next: res => {
        this.targetEmail.set(email);
        this.info.set(res.message || 'Nếu email tồn tại trong hệ thống, mã OTP đặt lại mật khẩu đã được gửi.');
        this.step.set('reset');
        this.startCountdown();
      },
      error: (err: unknown) => this.error.set(this.mapError(err, 'Không thể gửi mã OTP lúc này. Vui lòng thử lại.')),
    });
  }

  protected resendOtp(): void {
    if (this.resending() || this.resendCountdown() > 0 || !this.targetEmail()) return;
    this.resending.set(true);
    this.error.set(null);

    this.auth.forgotPassword(this.targetEmail()).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.resending.set(false)),
    ).subscribe({
      next: res => {
        this.info.set(res.message || 'Mã OTP mới đã được gửi nếu email tồn tại trong hệ thống.');
        this.startCountdown();
      },
      error: (err: unknown) => this.error.set(this.mapError(err, 'Không thể gửi lại mã OTP lúc này.')),
    });
  }

  protected changeEmail(): void {
    this.stopCountdown();
    this.resendCountdown.set(0);
    this.error.set(null);
    this.info.set(null);
    this.resetForm.reset({ otp: '', password: '', confirmPassword: '' });
    this.step.set('email');
  }

  protected submitReset(): void {
    if (this.resetForm.invalid || this.submitting()) return;
    const { otp, password } = this.resetForm.getRawValue();
    this.submitting.set(true);
    this.error.set(null);

    this.auth.resetPassword({
      email: this.targetEmail(),
      otp: otp.trim(),
      newPassword: password,
    }).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.submitting.set(false)),
    ).subscribe({
      next: res => {
        this.stopCountdown();
        this.info.set(res.message || 'Đặt lại mật khẩu thành công. Bạn có thể đăng nhập bằng mật khẩu mới.');
        this.step.set('done');
      },
      error: (err: unknown) => this.error.set(this.mapError(err, 'Không thể đặt lại mật khẩu. Vui lòng kiểm tra lại mã OTP.')),
    });
  }

  private startCountdown(): void {
    this.stopCountdown();
    this.resendCountdown.set(RESEND_COOLDOWN_SECONDS);
    this.countdownTimer = setInterval(() => {
      const next = this.resendCountdown() - 1;
      if (next <= 0) {
        this.resendCountdown.set(0);
        this.stopCountdown();
      } else {
        this.resendCountdown.set(next);
      }
    }, 1000);
  }

  private stopCountdown(): void {
    if (this.countdownTimer !== null) {
      clearInterval(this.countdownTimer);
      this.countdownTimer = null;
    }
  }

  private mapError(err: unknown, fallback: string): string {
    if (err instanceof HttpErrorResponse) {
      if (err.status === 429) return rateLimitMessage(err);
      if (typeof err.error?.detail === 'string' && err.error.detail.trim()) return err.error.detail;
    }
    return fallback;
  }
}

