import BatchImageUpload from './BatchImageUpload';
import { useEffect, useRef, useState } from 'react';
import { clearSession, getSession } from '../lib/auth';

export default function AdminProductImages({ productId, session, disabled, onBusyChange }) {
  const [images, setImages] = useState([]), [loading, setLoading] = useState(true);
  const [busy, setBusy] = useState(false), [blocked, setBlocked] = useState(false);
  const [error, setError] = useState(''), [notice, setNotice] = useState('');
  const [sortOrder, setSortOrder] = useState('0');
  const [selected, setSelected] = useState(null), [retry, setRetry] = useState(0);
  const dialog = useRef(null), lock = useRef(false), alive = useRef(false);
  const [processing, setProcessing] = useState(false);
  const path = `/api/admin/products/${productId}/images`;
  const valid = () => alive.current && getSession() === session;
  useEffect(() => { alive.current = true; return () => { alive.current = false; }; }, []);
  async function request(url, method = 'GET', body, signal) {
    const response = await fetch(url, { method, body, signal, headers: { Accept: 'application/json', Authorization: `Bearer ${session.accessToken}` } });
    if (!valid()) throw new DOMException('Session changed', 'AbortError');
    if (response.status === 401) { clearSession(); throw new DOMException('Session ended', 'AbortError'); }
    if (!response.ok) {
      const detail = await response.json().catch(() => ({}));
      const error = new Error(response.status === 400 ? detail.message || 'Ảnh hoặc thông tin chưa hợp lệ.' : response.status === 413 ? 'Ảnh quá lớn. Hãy chọn ảnh dưới 5 MB.' : response.status === 403 ? 'Bạn không có quyền quản lý ảnh.' : response.status === 404 ? 'Sản phẩm hoặc ảnh không còn tồn tại. Tải lại danh sách để kiểm tra.' : 'Chưa thực hiện được yêu cầu.');
      error.status = response.status; throw error;
    }
    const result = response.status === 204 ? null : await response.json();
    if (!valid()) throw new DOMException('Session changed', 'AbortError');
    return result;
  }
  async function read(signal) {
    const result = await request(path, 'GET', undefined, signal);
    if (!Array.isArray(result)) throw new Error('Danh sách ảnh chưa hợp lệ.');
    if (signal?.aborted || !valid()) return;
    setImages(result); setBlocked(false);
    const highestOrder = result.reduce((highest, image) => Math.max(highest, image.sortOrder), -1);
    setSortOrder(String(Math.min(highestOrder + 1, 2147483647)));
  }
  useEffect(() => {
    if (session?.user.role !== 'Admin') return;
    const controller = new AbortController(); setLoading(true); setError('');
    read(controller.signal).catch(e => { if (!controller.signal.aborted && valid() && e.name !== 'AbortError') { setError(e.message); setBlocked(true); } }).finally(() => { if (!controller.signal.aborted && valid()) setLoading(false); });
    return () => controller.abort();
  }, [productId, session, retry]);
  async function mutate(method, body, imageId) {
    if (lock.current || disabled || blocked || loading || processing) return;
    lock.current = true; setBusy(true); onBusyChange(true); setError(''); setNotice('');
    dialog.current?.close();
    let saved = false;
    try {
      await request(imageId ? `${path}/${imageId}` : path, method, body); saved = true;

      setNotice(method === 'POST' ? 'Đã tải ảnh lên.' : 'Đã xóa ảnh.');
      await read();
    } catch (e) {
      if (valid() && e.name !== 'AbortError') {
        const uncertain = saved || ![400, 413].includes(e.status);
        setBlocked(uncertain);
        setError(saved ? 'Thao tác đã thành công nhưng chưa tải lại được danh sách. Bấm Tải lại ảnh để kiểm tra.' : uncertain ? `${e.message} Kết quả có thể chưa rõ; tải lại ảnh để kiểm tra trước khi thao tác tiếp.` : e.message);
      }
    } finally { lock.current = false; if (valid()) { setBusy(false); onBusyChange(false); } }
  }
  return <section className="product-form-card admin-images" aria-labelledby="images-title" aria-busy={busy || loading}>
    <div className="admin-list-heading"><h2 id="images-title">Ảnh sản phẩm</h2><button type="button" disabled={busy || disabled || loading || processing} onClick={() => setRetry(value => value + 1)}>Tải lại ảnh</button></div>
    <p className="admin-note">Ảnh sắp theo thứ tự tăng dần; cùng thứ tự thì ảnh thêm trước đứng trước. Mỗi chiều ảnh tối đa 4096 pixel.</p>
    {error && <p className="cart-alert" role="alert">{error}</p>}{notice && <p className="cart-success" role="status">{notice}</p>}
    {loading ? <p role="status">Đang tải danh sách ảnh…</p> : images.length ? <ul className="admin-image-grid">{images.map(image => <li key={image.id}>
      <img key={`${image.url}-${retry}`} src={image.url} alt={image.altText || 'Ảnh sản phẩm'} onLoad={e => { e.currentTarget.nextElementSibling.hidden = true; }} onError={e => { e.currentTarget.hidden = true; e.currentTarget.nextElementSibling.hidden = false; }} />
      <p hidden>Không tải được file ảnh.</p><strong>{image.altText || 'Chưa có mô tả'}</strong><span>Thứ tự: {image.sortOrder}</span>
      <button className="admin-cancel" type="button" disabled={busy || disabled || blocked || processing} onClick={() => { setSelected(image); dialog.current.showModal(); }}>Xóa ảnh {image.id}</button>
    </li>)}</ul> : !blocked && <p>Chưa có ảnh sản phẩm.</p>}
    <BatchImageUpload nextOrder={sortOrder} disabled={busy || disabled || blocked || loading} onBusyChange={value => { setProcessing(value); onBusyChange(value); }} onUpload={async body => { const result = await request(path, 'POST', body); if (!Number.isInteger(result?.id)) throw new Error('Chưa xác nhận được ảnh đã lưu.'); }} onComplete={read} />
    <dialog className="cart-confirm" ref={dialog} aria-labelledby="delete-image-title"><h2 id="delete-image-title">Xóa ảnh sản phẩm?</h2><p>{selected?.altText || 'Ảnh đã chọn'} sẽ bị xóa khỏi sản phẩm. Bạn có thể tải ảnh lên lại sau.</p><div><button type="button" autoFocus onClick={() => dialog.current.close()}>Giữ ảnh</button><button type="button" className="cart-primary" disabled={busy || disabled || blocked || processing} onClick={() => mutate('DELETE', undefined, selected?.id)}>Xác nhận xóa ảnh</button></div></dialog>
  </section>;
}
