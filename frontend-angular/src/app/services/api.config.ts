// Tự động dùng http://localhost:5000/api khi chạy ng serve (cổng 4200),
// và dùng đường dẫn tương đối /api khi chạy qua Backend hoặc link public HTTPS.
export const API_BASE_URL =
  typeof window !== 'undefined' && window.location.port === '4200'
    ? 'http://localhost:5000/api'
    : '/api';
