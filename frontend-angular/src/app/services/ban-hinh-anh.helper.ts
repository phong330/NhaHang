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
 * Bản đồ 20 ảnh bàn ăn cục bộ riêng biệt (tỷ lệ 4:3, ảnh chụp thực tế minh họa)
 * đồng nhất giữa Database (BanAn.Hinh), Customer (Đặt bàn, Lịch sử), Staff và Admin.
 */
const ANH_BAN_THEO_MA: Record<string, string> = {
  B01: '/images/tables/b01.jpg',
  B02: '/images/tables/b02.jpg',
  B03: '/images/tables/b03.jpg',
  B04: '/images/tables/b04.jpg',
  B05: '/images/tables/b05.jpg',
  B06: '/images/tables/b06.jpg',
  B07: '/images/tables/b07.jpg',
  B08: '/images/tables/b08.jpg',
  B09: '/images/tables/b09.jpg',
  B10: '/images/tables/b10.jpg',
  B11: '/images/tables/b11.jpg',
  B12: '/images/tables/b12.jpg',
  B13: '/images/tables/b13.jpg',
  B14: '/images/tables/b14.jpg',
  B15: '/images/tables/b15.jpg',
  B16: '/images/tables/b16.jpg',
  B17: '/images/tables/b17.jpg',
  B18: '/images/tables/b18.jpg',
  B19: '/images/tables/b19.jpg',
  B20: '/images/tables/b20.jpg'
};

/**
 * Ánh xạ ảnh bàn ăn cục bộ đồng nhất (tỷ lệ 4:3):
 * 1. Ưu tiên ảnh local hợp lệ trong DB (`ban.hinh` bắt đầu bằng `/images/tables/`).
 * 2. Ánh xạ trực tiếp theo mã bàn B01..B20 để thống nhất tuyệt đối giữa Customer, Staff, Admin và Lịch sử đặt bàn.
 * 3. Nếu là bàn mới tạo chưa có ảnh riêng, fallback theo đúng Khu vực (Khu A, Khu B, VIP) & Sức chứa (2, 4, 6, 8).
 */
export function layAnhBanLocal(
  ban?: { id?: number | null; hinh?: string | null; loai?: string | null; sucChua?: number | null; tenBan?: string | null } | null
): string {
  const dbImg = (ban?.hinh || '').trim();
  if (dbImg.startsWith('/images/tables/')) {
    return dbImg;
  }

  const ma = layMaBan({ id: ban?.id ?? undefined, tenBan: ban?.tenBan });
  if (ANH_BAN_THEO_MA[ma]) {
    return ANH_BAN_THEO_MA[ma];
  }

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
 * Lọc và sắp xếp bàn khả dụng cho khách chọn (Bước 2 Đặt bàn):
 * - Không hiển thị bàn có sức chứa nhỏ hơn số khách đã chọn.
 * - Lọc theo khu vực (Tất cả / Khu A / Khu B / Khu VIP) và loại trùng lặp.
 * - Sắp xếp ổn định theo thứ tự ưu tiên:
 *   1. Sức chứa vừa đủ với số khách nhất (vd: 2 khách -> bàn 2 chỗ trước, rồi 4 chỗ, 6 chỗ, 8 chỗ).
 *   2. Khu vực (Khu A -> Khu B -> Khu VIP).
 *   3. Mã bàn tăng dần theo số học (B01 -> B20).
 */
export function locVaSapXepBanDat(
  ds: BanAn[],
  khuVucLoc: string,
  soNguoi: number
): BanAn[] {
  const minGuests = Math.max(1, Number(soNguoi) || 1);
  const seen = new Set<number>();
  const filtered: BanAn[] = [];

  for (const b of ds || []) {
    if (seen.has(b.id)) continue;
    seen.add(b.id);
    if ((b.sucChua || 0) < minGuests) {
      continue;
    }
    const kv = chuanHoaKhuVuc(b.loai);
    if (khuVucLoc !== 'TatCa' && kv !== chuanHoaKhuVuc(khuVucLoc)) {
      continue;
    }
    filtered.push(b);
  }

  return filtered.sort((a, b) => {
    // 1. Ưu tiên bàn có sức chứa vừa đủ với số khách nhất
    const capDiff = (a.sucChua || 0) - (b.sucChua || 0);
    if (capDiff !== 0) return capDiff;

    // 2. Cùng sức chứa: sắp xếp theo khu vực (Khu A -> Khu B -> Khu VIP)
    const kvA = THU_TU_KHU_VUC[chuanHoaKhuVuc(a.loai)];
    const kvB = THU_TU_KHU_VUC[chuanHoaKhuVuc(b.loai)];
    if (kvA !== kvB) return kvA - kvB;

    // 3. Cùng sức chứa và khu vực: sắp xếp theo mã bàn tăng dần (B01 -> B20)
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
