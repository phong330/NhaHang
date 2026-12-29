/**
 * Module ánh xạ hình ảnh cục bộ tập trung cho toàn bộ 50 món ăn thực tế (tỷ lệ 4:3).
 * Đảm bảo cùng một món ăn hiển thị nhất quán trên Trang chủ, Thực đơn, Đặt món trước,
 * Chatbot AI và trang Quản lý Thực đơn của Admin mà không cần sửa Database/Backend.
 */

export const ANH_DU_PHONG_LOCAL = '/images/fallback-neutral.svg';
export const ANH_HERO_NHA_HANG = '/images/hero/hero-nha-hang.jpg';

/**
 * Lấy đường dẫn ảnh local chuẩn (/images/dishes/mon-01.jpg .. mon-50.jpg)
 * cho các món ăn thuộc danh sách 50 món chuẩn; nếu là món mới do Admin thêm
 * (Id > 50) có URL ảnh riêng thì ưu tiên dùng URL đó, nếu trống thì dùng ảnh dự phòng cục bộ.
 */
export function layAnhMonLocal(mon?: { id?: number | null; hinh?: string | null } | null): string {
  const id = Number(mon?.id || 0);
  if (id >= 1 && id <= 50) {
    return `/images/dishes/mon-${String(id).padStart(2, '0')}.jpg`;
  }
  const url = (mon?.hinh || '').trim();
  return url || ANH_DU_PHONG_LOCAL;
}
