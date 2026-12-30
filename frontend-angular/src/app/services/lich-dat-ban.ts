const KHUNG_GIO_DAT_BAN = [
  { gio: '10:00', label: '10:00 (Ca trưa)' },
  { gio: '10:30', label: '10:30 (Ca trưa)' },
  { gio: '11:00', label: '11:00 (Ca trưa)' },
  { gio: '11:30', label: '11:30 (Ca trưa)' },
  { gio: '12:00', label: '12:00 (Ca trưa)' },
  { gio: '12:30', label: '12:30 (Ca trưa)' },
  { gio: '13:00', label: '13:00 (Ca trưa)' },
  { gio: '13:30', label: '13:30 (Ca trưa)' },
  { gio: '17:00', label: '17:00 (Ca tối)' },
  { gio: '17:30', label: '17:30 (Ca tối)' },
  { gio: '18:00', label: '18:00 (Ca tối)' },
  { gio: '18:30', label: '18:30 (Ca tối)' },
  { gio: '19:00', label: '19:00 (Ca tối)' },
  { gio: '19:30', label: '19:30 (Ca tối)' },
  { gio: '20:00', label: '20:00 (Ca tối)' },
  { gio: '20:30', label: '20:30 (Ca tối - Lượt cuối)' }
];

const GIO_VIET_NAM = 7 * 60 * 60 * 1000;
const THOI_GIAN_DAT_TRUOC = 15 * 60 * 1000;

export function ngayVietNam(lechNgay = 0, hienTai = new Date()): string {
  const gioVietNam = new Date(hienTai.getTime() + GIO_VIET_NAM + lechNgay * 24 * 60 * 60 * 1000);
  return gioVietNam.toISOString().slice(0, 10);
}

export function locKhungGioDatBan(ngay: string, hienTai = new Date()) {
  const nuaDem = new Date(`${ngay}T00:00:00+07:00`);
  if (!Number.isFinite(nuaDem.getTime()) || ngay !== ngayVietNam(0, nuaDem)) return [];

  const hanDat = hienTai.getTime() + THOI_GIAN_DAT_TRUOC;
  return KHUNG_GIO_DAT_BAN.filter(luot => Date.parse(`${ngay}T${luot.gio}:00+07:00`) > hanDat);
}
