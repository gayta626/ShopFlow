import { useEffect, useRef, useState } from 'react';

function Preview({ file, name }) {
  const [url, setUrl] = useState(null);
  useEffect(() => { const value = URL.createObjectURL(file); setUrl(value); return () => URL.revokeObjectURL(value); }, [file]);
  return <img src={url || undefined} alt={name} />;
}

export default function BatchImageUpload({ nextOrder, disabled, onUpload, onComplete, onBusyChange }) {
  const [items, setItems] = useState([]), [mode, setMode] = useState(''), [message, setMessage] = useState('');
  const lock = useRef(false), alive = useRef(false), stop = useRef(false), worker = useRef(null), rejectJob = useRef(null), timer = useRef(null);
  const update = (id, patch) => { if (alive.current) setItems(old => old.map(item => item.id === id ? { ...item, ...patch } : item)); };
  function closeWorker() { worker.current?.terminate(); worker.current = null; clearTimeout(timer.current); }
  useEffect(() => { alive.current = true; return () => { alive.current = false; stop.current = true; closeWorker(); rejectJob.current?.(new Error('Đã hủy xử lý.')); }; }, []);
  function add(event) {
    const files = [...event.target.files]; event.target.value = '';
    if (files.length + items.length > 20) { setMessage('Mỗi lượt tối đa 20 ảnh để giữ bộ nhớ ổn định.'); return; }
    const start = Math.max(Number(nextOrder), ...items.map(item => Number(item.order) + 1));
    const accepted = [], rejected = [];
    files.forEach(file => {
      if (!/\.(jpe?g|png)$/i.test(file.name) || !file.size || file.size > 5 * 1024 * 1024) { rejected.push(file.name); return; }
      accepted.push({ id: crypto.randomUUID(), file, result: null, useResult: false, alt: '', order: String(Math.min(start + accepted.length, 2147483647)), status: 'ready', error: '' });
    });
    setItems(old => [...old, ...accepted]); setMessage(rejected.length ? `Không nhận ảnh sai định dạng/rỗng/quá 5 MB: ${rejected.join(', ')}` : 'Đã chọn ảnh. Có thể xóa nền tất cả hoặc tải ảnh gốc lên.');
  }
  function removeBackground(file) {
    return new Promise((resolve, reject) => {
      rejectJob.current = reject;
      try {
        worker.current ??= new Worker('/background-worker/remove.js', { type: 'module' });
        worker.current.onmessage = ({ data }) => {
          if (data.status === 'progress') { if (alive.current) setMessage(`${file.name}: ${data.message}`); return; }
          clearTimeout(timer.current); rejectJob.current = null;
          if (data.status === 'done') resolve(new File([data.blob], `${file.name.replace(/\.[^.]+$/, '')}-no-background.png`, { type: 'image/png' }));
          else reject(new Error(data.message));
        };
        worker.current.onerror = () => { closeWorker(); rejectJob.current = null; reject(new Error('Không chạy được công cụ xóa nền.')); };
        timer.current = setTimeout(() => { closeWorker(); rejectJob.current = null; reject(new Error('Xử lý quá lâu. Hãy thử ảnh nhỏ hơn.')); }, 300000);
        worker.current.postMessage(file);
      } catch (error) { closeWorker(); rejectJob.current = null; reject(error); }
    });
  }
  async function run(kind, onlyId) {
    if (lock.current || disabled) return;
    const queue = items.filter(item => (!onlyId || item.id === onlyId) && !['done', 'uncertain'].includes(item.status) && (kind === 'remove' || item.status !== 'needs-choice'));
    if (!queue.length) return;
    if (kind === 'upload' && queue.some(item => item.order === '' || !Number.isInteger(Number(item.order)) || Number(item.order) < 0 || Number(item.order) > 2147483647 || item.alt.trim().length > 200)) { setMessage('Kiểm tra mô tả tối đa 200 ký tự và thứ tự nguyên không âm.'); return; }
    lock.current = true; stop.current = false; setMode(kind); onBusyChange(true); setMessage('');
    try {
      for (const item of queue) {
        if (stop.current || !alive.current) break;
        update(item.id, { status: kind === 'remove' ? 'removing' : 'uploading', error: '' });
        if (kind === 'remove') {
          try { const result = await removeBackground(item.file); update(item.id, { result, useResult: true, status: 'ready' }); }
          catch (error) { update(item.id, { status: 'needs-choice', result: null, useResult: false, error: error.message }); }
        } else {
          const body = new FormData(); body.append('file', item.useResult ? item.result : item.file); body.append('altText', item.alt.trim()); body.append('sortOrder', item.order);
          try { await onUpload(body); update(item.id, { status: 'done' }); }
          catch (error) {
            const known = [400, 413].includes(error.status);
            update(item.id, { status: known ? 'error' : 'uncertain', error: known ? error.message : 'Chưa rõ kết quả. Kiểm tra danh sách ảnh đã lưu trước khi quyết định gửi lại.' });
            if (!known) { stop.current = true; break; }
          }
        }
      }
      if (kind === 'upload' && alive.current) {
        try { await onComplete(); } catch { if (alive.current) setMessage('Chưa tải lại được danh sách ảnh đã lưu. Bấm Tải lại ảnh để kiểm tra.'); }
      } else if (alive.current && !stop.current) setMessage('Đã xử lý lượt ảnh. Xem lại kết quả trước khi bấm Tải tất cả lên. Ảnh lỗi chưa được chọn để upload.');
    } finally { closeWorker(); lock.current = false; if (alive.current) { setMode(''); onBusyChange(false); } }
  }
  function cancel() {
    stop.current = true;
    if (mode === 'remove') { closeWorker(); rejectJob.current?.(new Error('Đã hủy xử lý.')); rejectJob.current = null; }
    setMessage(mode === 'upload' ? 'Sẽ dừng sau ảnh đang upload để nhận rõ kết quả.' : 'Đã dừng xóa nền; giữ các kết quả đã xử lý.');
  }
  const pending = items.filter(item => ['ready', 'error'].includes(item.status)).length;
  return <section className="admin-image-upload batch-upload" aria-label="Tải nhiều ảnh" aria-busy={Boolean(mode)}>
    <h3>Thêm ảnh sản phẩm</h3><p>Chọn tối đa 20 ảnh mỗi lượt, JPG/PNG tối đa 5 MB/ảnh. Thứ tự được điền tăng dần; bạn vẫn sửa được từng ảnh.</p>
    <label className="product-field">Chọn ảnh<input type="file" multiple accept="image/jpeg,image/png,.jpg,.jpeg,.png" disabled={Boolean(mode) || disabled} onChange={add} /></label>
    {items.length > 0 && <div className="background-actions"><button type="button" disabled={Boolean(mode) || disabled || !items.some(item => !['done','uncertain'].includes(item.status))} onClick={() => run('remove')}>Xóa nền tất cả</button><button type="button" className="cart-primary" disabled={Boolean(mode) || disabled || !pending} onClick={() => run('upload')}>Tải tất cả lên ({pending})</button>{mode && <button type="button" onClick={cancel}>Dừng xử lý</button>}<button type="button" disabled={Boolean(mode) || disabled} onClick={() => setItems(old => old.filter(item => item.status !== 'done'))}>Dọn ảnh đã tải</button></div>}
    {message && <p role="status">{message}</p>}
    <p className="admin-note">Xóa nền chạy lần lượt trên máy của bạn và dùng lại mô hình trong cả lượt. Ảnh chỉ được gửi lên cửa hàng khi bạn bấm Tải tất cả lên.</p>
    <ul className="batch-image-grid">{items.map((item, index) => <li key={item.id}>
      <strong>{index + 1}. {item.file.name}</strong><div className="batch-image-preview"><Preview file={item.useResult && item.result ? item.result : item.file} name={item.alt || item.file.name} /></div>
      <p>{item.status === 'done' ? 'Đã tải lên' : item.status === 'removing' ? 'Đang xóa nền…' : item.status === 'uploading' ? 'Đang tải lên…' : item.useResult ? 'Sẽ tải: PNG đã xóa nền' : 'Sẽ tải: ảnh gốc'}</p>
      {item.error && <p className="cart-alert" role="alert">{item.error}</p>}
      <fieldset disabled={Boolean(mode) || disabled || ['done','uncertain'].includes(item.status)}>
        <label className="product-field">Mô tả ảnh {index + 1}<input maxLength={200} value={item.alt} onChange={e => update(item.id, { alt: e.target.value })} /></label>
        <label className="product-field">Thứ tự ảnh {index + 1}<input type="number" min="0" max="2147483647" step="1" value={item.order} onChange={e => update(item.id, { order: e.target.value })} /></label>
        <div className="background-actions"><button type="button" onClick={() => run('remove', item.id)}>Xóa nền ảnh này</button><button type="button" onClick={() => update(item.id, { useResult: false, status: 'ready', error: '' })}>Giữ ảnh gốc</button>{item.result && <button type="button" onClick={() => update(item.id, { useResult: true, status: 'ready', error: '' })}>Dùng ảnh đã xóa nền</button>}</div>
      </fieldset>
      {item.status === 'uncertain' && <button type="button" disabled={Boolean(mode) || disabled} onClick={() => { if (window.confirm('Bạn đã kiểm tra danh sách ảnh đã lưu và chắc chắn ảnh này chưa được upload? Gửi lại khi ảnh đã lưu có thể tạo ảnh trùng.')) update(item.id, { status: 'ready', error: '' }); }}>Đã kiểm tra chưa lưu, cho phép thử lại</button>}
      <button type="button" disabled={Boolean(mode) || disabled} onClick={() => setItems(old => old.filter(value => value.id !== item.id))}>Bỏ khỏi lượt chọn</button>
    </li>)}</ul>
  </section>;
}
