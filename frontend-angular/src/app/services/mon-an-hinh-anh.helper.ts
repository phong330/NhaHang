import { ANH_MAU_CU_THEO_ID } from './anh-mau-thuc-don';

/**
 * Module ánh xạ hình ảnh cục bộ tập trung cho toàn bộ 50 món ăn thực tế (tỷ lệ 4:3).
 * Đảm bảo cùng một món ăn hiển thị nhất quán trên Trang chủ, Thực đơn, Đặt món trước,
 * Chatbot AI và trang Quản lý Thực đơn của Admin mà không cần sửa Database/Backend.
 */

export const ANH_DU_PHONG_LOCAL = '/images/fallback-neutral.svg';
export const ANH_HERO_NHA_HANG = '/images/hero/hero-nha-hang.jpg';

/**
 * Dùng ảnh tối ưu cho các món vẫn dùng hình mặc định. Ảnh thay thế do Admin
 * lưu được dùng ở cả thẻ, chi tiết và trang chủ.
 */
export function layAnhMonLocal(
  mon?: { id?: number | null; hinh?: string | null } | null,
  kichThuoc: 'goc' | 'the' = 'goc'
): string {
  const id = Number(mon?.id || 0);
  const url = (mon?.hinh || '').trim();
  if (id >= 1 && id <= 50) {
    const tenFile = `mon-${String(id).padStart(2, '0')}.jpg`;
    const anhMacDinh = `/images/dishes/${tenFile}`;
    if (url && url !== anhMacDinh && url !== anhMacDinh.slice(1) && url !== ANH_MAU_CU_THEO_ID[id - 1]) {
      return url;
    }
    const thuMuc = kichThuoc === 'the' ? 'the/' : '';
    return `/images/dishes/${thuMuc}${tenFile}`;
  }
  return url || ANH_DU_PHONG_LOCAL;
}
