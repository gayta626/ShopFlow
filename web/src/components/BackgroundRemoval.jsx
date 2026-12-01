import { useEffect, useRef, useState } from 'react';

export default function BackgroundRemoval({ file, disabled, onChange, onBusyChange }) {
  const [result, setResult] = useState(null), [useResult, setUseResult] = useState(false);
  const [busy, setBusy] = useState(false), [message, setMessage] = useState('');
  const [urls, setUrls] = useState({});
  const worker = useRef(null), timeout = useRef(null);
  const stop = () => { worker.current?.terminate(); worker.current = null; clearTimeout(timeout.current); };
  useEffect(() => {
    setResult(null); setUseResult(false); setMessage(''); setBusy(false); onBusyChange(false); onChange(null);
    return stop;
  }, [file]);
  useEffect(() => {
    const original = file ? URL.createObjectURL(file) : null, cutout = result ? URL.createObjectURL(result) : null;
    setUrls({ original, cutout });
    return () => { if (original) URL.revokeObjectURL(original); if (cutout) URL.revokeObjectURL(cutout); };
  }, [file, result]);
  function finish() { stop(); setBusy(false); onBusyChange(false); }
  function remove() {
    if (disabled || busy || worker.current || !file) return;
    if (!/\.(jpe?g|png)$/i.test(file.name) || !file.size || file.size > 5 * 1024 * 1024) { setMessage('Chọn ảnh JPG/PNG tối đa 5 MB.'); return; }
    setResult(null); setUseResult(false); onChange(null);
    setBusy(true); onBusyChange(true); setMessage('Đang chuẩn bị công cụ…');
    try {
      worker.current = new Worker('/background-worker/remove.js', { type: 'module' });
      worker.current.onmessage = ({ data }) => {
        if (data.status === 'progress') { setMessage(data.message); return; }
        if (data.status === 'done') {
          setResult(new File([data.blob], `${file.name.replace(/\.[^.]+$/, '')}-no-background.png`, { type: 'image/png' }));
          setMessage('Kiểm tra viền sản phẩm rồi chọn Dùng ảnh đã xóa nền.');
        } else setMessage(data.message);
        finish();
      };
      worker.current.onerror = () => { setMessage('Không khởi chạy được công cụ. Bạn có thể thử lại hoặc dùng ảnh gốc.'); finish(); };
      timeout.current = setTimeout(() => { setMessage('Xử lý quá lâu. Hãy thử ảnh nhỏ hơn hoặc dùng ảnh gốc.'); finish(); }, 300000);
      worker.current.postMessage(file);
    } catch { setMessage('Trình duyệt chưa chạy được công cụ xóa nền.'); finish(); }
  }
  if (!file) return null;
  return <div className="background-removal">
    <p>Xóa nền trên máy của bạn. Lần đầu cần tải mô hình; ảnh chỉ được gửi lên cửa hàng khi bấm Tải ảnh lên.</p>
    <div className="background-previews"><figure><div><img src={urls.original} alt="Ảnh gốc trước khi upload" /></div><figcaption>Ảnh gốc</figcaption></figure>{result && <figure><div className="transparent-preview"><img src={urls.cutout} alt="Ảnh xem trước sau xóa nền" /></div><figcaption>Ảnh đã xóa nền</figcaption></figure>}</div>
    <div className="background-actions"><button type="button" disabled={disabled || busy} onClick={remove}>Xóa nền</button>{busy && <button type="button" onClick={() => { finish(); setMessage('Đã hủy xử lý.'); }}>Hủy xử lý</button>}{result && <><button type="button" disabled={disabled || busy} aria-pressed={useResult} onClick={() => { setUseResult(true); onChange(result); }}>Dùng ảnh đã xóa nền</button><button type="button" disabled={disabled || busy} aria-pressed={!useResult} onClick={() => { setUseResult(false); onChange(null); }}>Giữ ảnh gốc</button></>}</div>
    {message && <p role="status">{message}</p>}{result && <p>Sẽ upload: {useResult ? 'ảnh PNG đã xóa nền' : 'ảnh gốc'}.</p>}
  </div>;
}
