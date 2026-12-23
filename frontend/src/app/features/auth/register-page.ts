import { HttpErrorResponse } from '@angular/common/http';
import { ChangeDetectionStrategy, Component, DestroyRef, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { FormBuilder, ReactiveFormsModule, Validators } from '@angular/forms';
import { ActivatedRoute, Router, RouterLink } from '@angular/router';
import { finalize } from 'rxjs';
import { AuthService } from '../../core/auth/auth.service';
import { AuthField } from './auth-field';
import {
  applyValidationProblem, emailErrors, fieldError, identityPassword, identityPasswordHint,
  matchingPasswords, nonBlank, rateLimitMessage,
} from './auth-form';

@Component({
  imports: [ReactiveFormsModule, RouterLink, AuthField],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './register-page.html',
})
export class RegisterPage {
  private readonly auth = inject(AuthService);
  private readonly router = inject(Router);
  private readonly route = inject(ActivatedRoute);
  private readonly destroyRef = inject(DestroyRef);

  protected readonly form = inject(FormBuilder).nonNullable.group({
    displayName: ['', [nonBlank, Validators.maxLength(100)]],
    email: ['', [Validators.required, Validators.email]],
    password: ['', [Validators.required, identityPassword]],
    confirmPassword: ['', Validators.required],
  }, { validators: matchingPasswords });
  protected readonly submitting = signal(false);
  protected readonly feedback = signal<string | null>(null);
  protected readonly passwordHint = identityPasswordHint;

  protected get displayNameError(): string | null {
    return fieldError(this.form.controls.displayName, {
      required: 'Vui lòng nhập tên hiển thị.',
      maxlength: 'Tên hiển thị tối đa 100 ký tự.',
    });
  }

  protected get emailError(): string | null {
    return fieldError(this.form.controls.email, emailErrors);
  }

  protected get passwordError(): string | null {
    return fieldError(this.form.controls.password, {
      required: 'Vui lòng nhập mật khẩu.',
      identityPassword: identityPasswordHint,
    });
  }

  protected get confirmationError(): string | null {
    const control = this.form.controls.confirmPassword;
    return fieldError(control, { required: 'Vui lòng xác nhận mật khẩu.' }) ??
      (control.touched && this.form.hasError('passwordMismatch') ? 'Mật khẩu xác nhận không khớp.' : null);
  }

  protected submit(): void {
    if (this.form.invalid || this.submitting()) {
      return;
    }
    this.feedback.set(null);
    this.submitting.set(true);
    const { email, displayName, password, confirmPassword } = this.form.getRawValue();

    this.auth.register({ email: email.trim(), displayName: displayName.trim(), password, confirmPassword }).pipe(
      takeUntilDestroyed(this.destroyRef),
      finalize(() => this.submitting.set(false)),
    ).subscribe({
      next: () => void this.router.navigate(['/login'], {
        queryParams: { returnUrl: this.route.snapshot.queryParamMap.get('returnUrl') },
        state: { registered: true },
      }),
      error: (error: unknown) => {
        if (error instanceof HttpErrorResponse && error.status === 429) {
          this.feedback.set(rateLimitMessage(error));
        } else if (error instanceof HttpErrorResponse && error.status === 409) {
          this.form.controls.email.setErrors({ server: 'Email này đã được sử dụng cho một tài khoản khác.' });
          this.feedback.set('Vui lòng dùng địa chỉ email khác hoặc đăng nhập.');
        } else if (error instanceof HttpErrorResponse && error.status === 400) {
          applyValidationProblem(this.form, error, {
            displayName: 'Kiểm tra lại tên hiển thị.',
            email: 'Kiểm tra lại địa chỉ email.',
            password: identityPasswordHint,
            confirmPassword: 'Kiểm tra lại mật khẩu xác nhận.',
          });
          this.feedback.set('Vui lòng kiểm tra lại thông tin và thử lại.');
        } else {
          this.feedback.set('Không thể tạo tài khoản lúc này. Vui lòng thử lại.');
        }
      },
    });
  }
}
