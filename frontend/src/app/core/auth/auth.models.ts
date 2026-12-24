export interface LoginRequest {
  email: string;
  password: string;
  rememberMe?: boolean;
}

export interface ForgotPasswordRequest {
  email: string;
}

export interface ResetPasswordRequest {
  email: string;
  otp: string;
  newPassword: string;
}

export interface PasswordResetMessageResponse {
  message: string;
}

export interface RegisterRequest extends LoginRequest {
  confirmPassword: string;
  displayName: string;
}

export interface AuthResponse {
  accessToken: string;
  tokenType: string;
  expiresAt: string;
}

export interface UserInfoResponse {
  id: string;
  email: string;
  displayName: string;
  roles: string[];
}

export interface UpdateProfileRequest {
  displayName: string;
  rememberMe?: boolean;
}

export interface ChangePasswordRequest {
  currentPassword: string;
  newPassword: string;
  rememberMe?: boolean;
}

export interface ProfileSessionResponse {
  user: UserInfoResponse;
  token: AuthResponse;
  message: string;
}
