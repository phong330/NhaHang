import { BanAn } from '../models/ban-an';

/**
 * Module tập trung quản lý ánh xạ ảnh bàn ăn cục bộ (4:3), tách mã bàn B01-B20,
 * sắp xếp chuẩn theo số thứ tự / khu vực / sức chứa và định dạng ngày/giờ/tiền tệ.
 * Được tái sử dụng đồng nhất trên Customer (Đặt bàn, Lịch sử), Staff và Admin.
 */

export type KhuVucChuan = 'KhuA' | 'KhuB' | 'VIP';

const THU_TU_KHU_VUC: Record<KhuVucChuan, number> = {
  KhuA: 1,
  KhuB: 2,
  VIP: 3
};

/**
 * Chuẩn hóa mã khu vực từ dữ liệu DB về 3 khu vực chuẩn: KhuA, KhuB, VIP.
 */
export function chuanHoaKhuVuc(loai?: string | null): KhuVucChuan {
  const raw = (loai || '').trim().toLowerCase();
  if (raw === 'vip' || raw.includes('vip')) return 'VIP';
  if (raw === 'khub' || raw.includes('sanvuon') || raw.includes('ngoaitroi') || raw.includes('khu b')) return 'KhuB';
  return 'KhuA';
}

/**
 * Nhãn khu vực hiển thị thống nhất trên toàn hệ thống (không dùng emoji).
 */
export function tenKhuVucChuan(loai?: string | null): string {
  const kv = chuanHoaKhuVuc(loai);
  switch (kv) {
    case 'KhuA': return 'Khu vực A';
    case 'KhuB': return 'Khu vực B';
    case 'VIP': return 'Khu VIP';
  }
}

export function moTaKhuVuc(loai?: string | null): string {
  const kv = chuanHoaKhuVuc(loai);
  switch (kv) {
    case 'KhuA': return 'Trong nhà, ấm cúng';
    case 'KhuB': return 'Sân vườn, thoáng mát';
    case 'VIP': return 'Phòng riêng sang trọng';
  }
}

/**
 * Trích xuất mã bàn chuẩn dạng B01..B20 từ tên bàn (vd: "B03 - Bàn 4 khách Khu A" -> "B03").
 */
export function layMaBan(ban?: { id?: number; tenBan?: string | null } | string | null): string {
  const ten = typeof ban === 'string' ? ban : (ban?.tenBan || '');
  const match = ten.match(/\b(B\d{1,3})\b/i);
  if (match) {
    const num = parseInt(match[1].slice(1), 10);
    return `B${String(num).padStart(2, '0')}`;
  }
  const id = typeof ban === 'object' && ban?.id ? ban.id : 0;
  return id > 0 ? `B${String(id).padStart(2, '0')}` : 'B00';
}

/**
 * Trích xuất giá trị số của mã bàn (B01 -> 1, B10 -> 10, B20 -> 20) để sắp xếp chuẩn theo số học.
 */
export function laySoMaBan(ban?: { id?: number; tenBan?: string | null } | string | null): number {
  const ten = typeof ban === 'string' ? ban : (ban?.tenBan || '');
  const match = ten.match(/\bB(\d{1,3})\b/i);
  if (match) {
    return parseInt(match[1], 10);
  }
  return typeof ban === 'object' && ban?.id ? ban.id : 9999;
}

/**
 * Lấy phần tên hiển thị gọn không lặp lại mã bàn (vd: "B03 - Bàn 4 khách Khu A" -> "Bàn 4 khách Khu A").
 */
export function layTenBanHienThi(tenBan?: string | null): string {
  const raw = (tenBan || '').trim();
  const stripped = raw.replace(/^B\d{1,3}\s*[-–:]\s*/i, '').trim();
  return stripped || raw || 'Bàn ăn';
}

/**
 * Ánh xạ ảnh bàn ăn cục bộ đồng nhất (tỷ lệ 4:3) theo đúng Khu vực (Khu A, Khu B, VIP)
 * và đúng Sức chứa (2, 4, 6, 8+ chỗ). Không sử dụng ảnh quán cà phê / quầy bar / ảnh mạng dễ lỗi.
 */
export function layAnhBanLocal(ban?: { loai?: string | null; sucChua?: number | null; tenBan?: string | null } | null): string {
  const kv = chuanHoaKhuVuc(ban?.loai);
  const rawCap = Number(ban?.sucChua || 0);

  let cap = rawCap;
  if (cap <= 0 && ban?.tenBan) {
    const m = ban.tenBan.match(/(\d+)\s*(khách|chỗ|người)/i);
    if (m) cap = parseInt(m[1], 10);
  }

  let capBucket: 2 | 4 | 6 | 8 = 4;
  if (cap <= 2) capBucket = 2;
  else if (cap <= 4) capBucket = 4;
  else if (cap <= 6) capBucket = 6;
  else capBucket = 8;

  const prefix = kv === 'KhuA' ? 'khu-a' : kv === 'KhuB' ? 'khu-b' : 'vip';
  return `/images/tables/${prefix}-${capBucket}.jpg`;
}

/**
 * Sắp xếp bàn theo mã bàn tăng dần theo giá trị số (B01 -> B20) và loại trùng lặp.
 * Dùng cho trang quản lý bàn của Staff & Admin.
 */
export function sapXepBanTheoMa<T extends { id?: number; tenBan?: string }>(ds: T[]): T[] {
  const seen = new Set<string>();
  const unique: T[] = [];
  for (const item of ds || []) {
    const key = item.id != null ? `id:${item.id}` : `code:${layMaBan(item)}`;
    if (!seen.has(key)) {
      seen.add(key);
      unique.push(item);
    }
  }
  return unique.sort((a, b) => {
    const diff = laySoMaBan(a) - laySoMaBan(b);
    if (diff !== 0) return diff;
    return (a.id ?? 0) - (b.id ?? 0);
  });
}

/**
 * Sắp xếp bàn khả dụng cho khách chọn (Bước 2 Đặt bàn):
 * - Nếu lọc 'TatCa': nhóm theo Khu A -> Khu B -> Khu VIP.
 * - Trong từng khu vực: ưu tiên sức chứa vừa đủ gần với số khách nhất, cùng sức chứa xếp mã bàn tăng dần B01 -> B20.
 * - Loại bỏ hoàn toàn bàn trùng lặp.
 */
export function locVaSapXepBanDat(
  ds: BanAn[],
  khuVucLoc: string,
  soNguoi: number
): BanAn[] {
  const seen = new Set<number>();
  const filtered: BanAn[] = [];

  for (const b of ds || []) {
    if (seen.has(b.id)) continue;
    seen.add(b.id);
    const kv = chuanHoaKhuVuc(b.loai);
    if (khuVucLoc !== 'TatCa' && kv !== chuanHoaKhuVuc(khuVucLoc)) {
      continue;
    }
    filtered.push(b);
  }

  return filtered.sort((a, b) => {
    const kvA = THU_TU_KHU_VUC[chuanHoaKhuVuc(a.loai)];
    const kvB = THU_TU_KHU_VUC[chuanHoaKhuVuc(b.loai)];
    if (kvA !== kvB) return kvA - kvB;

    // Ưu tiên bàn có sức chứa vừa đủ nhất với số khách
    const fitA = Math.abs((a.sucChua || 0) - soNguoi);
    const fitB = Math.abs((b.sucChua || 0) - soNguoi);
    if (fitA !== fitB) return fitA - fitB;

    if ((a.sucChua || 0) !== (b.sucChua || 0)) {
      return (a.sucChua || 0) - (b.sucChua || 0);
    }

    return laySoMaBan(a) - laySoMaBan(b);
  });
}

/**
 * Nhóm danh sách bàn theo thứ tự chuẩn Khu A -> Khu B -> Khu VIP khi chọn 'TatCa'.
 */
export interface NhomBanTheoKhuVuc {
  khuVuc: KhuVucChuan;
  tenKhuVuc: string;
  moTa: string;
  danhSachBan: BanAn[];
}

export function nhomBanTheoKhuVuc(dsDaSapXep: BanAn[]): NhomBanTheoKhuVuc[] {
  const order: KhuVucChuan[] = ['KhuA', 'KhuB', 'VIP'];
  const groups: NhomBanTheoKhuVuc[] = [];

  for (const kv of order) {
    const list = dsDaSapXep.filter(b => chuanHoaKhuVuc(b.loai) === kv);
    if (list.length > 0) {
      groups.push({
        khuVuc: kv,
        tenKhuVuc: tenKhuVucChuan(kv),
        moTa: moTaKhuVuc(kv),
        danhSachBan: list
      });
    }
  }
  return groups;
}

/**
 * Định dạng ngày YYYY-MM-DD sang dd/MM/yyyy.
 */
export function dinhDangNgayVN(isoDate?: string | null): string {
  if (!isoDate) return '';
  const m = isoDate.match(/^(\d{4})-(\d{2})-(\d{2})/);
  if (m) return `${m[3]}/${m[2]}/${m[1]}`;
  return isoDate;
}

/**
 * Định dạng tiền VNĐ chuẩn (vd: 100.000 VNĐ).
 */
export function dinhDangTienVND(soTien?: number | null): string {
  return `${(soTien || 0).toLocaleString('vi-VN')} VNĐ`;
}
