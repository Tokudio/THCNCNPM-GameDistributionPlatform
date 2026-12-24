import { HttpContext, HttpErrorResponse } from '@angular/common/http';
import { REQUIRES_AUTH } from '../../core/auth/auth-api';

export const adminContext = () => new HttpContext().set(REQUIRES_AUTH, true);

export function catalogError(error: unknown): string {
  if (error instanceof HttpErrorResponse) {
    if (error.status === 401) return 'Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.';
    if (error.status === 403) return 'Thao tác này yêu cầu quyền Quản trị viên (Admin).';
    if (error.status === 404) return 'Không tìm thấy mục này. Có thể mục đã bị xóa.';
    if (error.status === 400 || error.status === 409) {
      const body = error.error as { detail?: unknown; errors?: Record<string, unknown> } | null;
      const fields = Object.values(body?.errors ?? {}).flat()
        .filter((message): message is string => typeof message === 'string');
      if (fields.length) return [...new Set(fields)].join(' ');
      if (typeof body?.detail === 'string') return body.detail;
      return error.status === 409 ? 'Thay đổi bị xung đột với dữ liệu hiện có.' : 'Vui lòng kiểm tra lại biểu mẫu và thử lại.';
    }
  }
  return 'Không thể kết nối đến danh mục lúc này. Vui lòng thử lại.';
}
