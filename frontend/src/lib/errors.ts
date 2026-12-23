/** Lấy thông báo để hiển thị từ một lỗi bất kỳ. */
export function errorMessage(err: unknown, fallback = 'Đã có lỗi xảy ra.'): string {
  return err instanceof Error && err.message ? err.message : fallback
}
