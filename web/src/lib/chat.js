import { clearSession, getSession } from './auth';

export async function sendChat(message, history, signal, searchContext = null) {
  const session = getSession();
  if (!session || session.user.role !== 'Customer') throw new Error('Hãy đăng nhập bằng tài khoản khách hàng.');
  const response = await fetch('/api/chat', {
    method: 'POST', signal,
    headers: { Accept: 'application/json', 'Content-Type': 'application/json', Authorization: `Bearer ${session.accessToken}` },
    body: JSON.stringify({ message, history, searchContext }),
  });
  if (session !== getSession()) throw new DOMException('Session changed', 'AbortError');
  const body = await response.json().catch(() => ({}));
  if (session !== getSession()) throw new DOMException('Session changed', 'AbortError');
  if (!response.ok) {
    if (response.status === 401) clearSession();
    const error = new Error(response.status === 429 ? 'Bạn đã đạt giới hạn chat. Hãy chờ trước khi gửi câu hỏi tiếp theo.'
      : response.status === 401 ? 'Phiên đăng nhập đã hết hạn.'
      : response.status === 403 ? 'Chat chỉ dành cho tài khoản khách hàng.'
      : response.status === 400 ? 'Câu hỏi hoặc lịch sử chưa hợp lệ. Hãy rút ngắn câu hỏi hoặc xóa hội thoại.'
      : response.status === 504 ? 'Tra cứu mất nhiều thời gian hơn dự kiến. Bạn có thể gửi lại khi sẵn sàng.'
      : 'Trợ lý đang chưa khả dụng. Bạn vẫn có thể xem catalog và mua hàng.');
    error.status = response.status;
    const retry = Number(response.headers.get('Retry-After') || body.retryAfterSeconds);
    error.retryAfter = response.status === 429 && Number.isFinite(retry) && retry > 0 ? Math.ceil(retry) : 0;
    throw error;
  }
  if (typeof body.answer !== 'string' || !Array.isArray(body.products) || !Array.isArray(body.sources)
      || !Number.isFinite(Date.parse(body.dataAsOf))) throw new Error('Phản hồi chưa hợp lệ. Vui lòng thử lại sau.');
  return body;
}

export function sourceUrl(source) {
  if (source.kind === 'product' && /^[1-9]\d*$/.test(String(source.id))) return `/products/${source.id}`;
  if (source.kind === 'policy' && ['shipping', 'cancellation', 'payment'].includes(source.id)) return `/api/store-policies/${source.id}`;
  return null;
}
