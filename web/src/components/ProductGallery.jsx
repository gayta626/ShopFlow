import { useEffect, useRef, useState } from 'react';
import { getJson } from '../lib/api';

export default function ProductGallery({ productId, productName }) {
  const [photos, setPhotos] = useState([]), [status, setStatus] = useState('loading');
  const [retry, setRetry] = useState(0), [failed, setFailed] = useState({});
  const [active, setActive] = useState(0), [instant, setInstant] = useState(false);
  const box = useRef(null), touch = useRef(null);
  useEffect(() => {
    const controller = new AbortController();
    setStatus('loading'); setPhotos([]); setActive(0); setFailed({});
    getJson(`products/${productId}/images`, controller.signal).then(images => {
      if (controller.signal.aborted) return;
      if (!Array.isArray(images) || images.some(image => !/^\/images\/products\/[a-f0-9]{32}\.(jpg|png)$/.test(image.url))) throw new Error('Invalid images');
      setPhotos(images.map((image, index) => ({ id: image.id, src: image.url, label: image.altText?.trim() || `${productName} — ảnh ${index + 1}` })));
      setStatus('ready');
    }).catch(() => { if (!controller.signal.aborted) setStatus('error'); });
    return () => controller.abort();
  }, [productId, productName, retry]);
  const change = (next, keyboard = false) => { if (!photos.length) return; setInstant(keyboard); setActive((next + photos.length) % photos.length); };
  const imageFailed = src => setFailed(previous => ({ ...previous, [src]: true }));
  const keys = event => {
    if (event.key === 'ArrowLeft' || event.key === 'ArrowRight') {
      event.preventDefault(); change(active + (event.key === 'ArrowRight' ? 1 : -1), true);
    }
  };
  if (status !== 'ready' || !photos.length) return <section className="detail-gallery gallery-feedback" aria-label="Ảnh sản phẩm" aria-busy={status === 'loading'}>
    <p role={status === 'error' ? 'alert' : 'status'}>{status === 'loading' ? 'Đang tải ảnh sản phẩm…' : status === 'error' ? 'Chưa tải được ảnh sản phẩm.' : 'Chưa có ảnh sản phẩm.'}</p>
    {status === 'error' && <button className="detail-primary" onClick={() => setRetry(value => value + 1)}>Tải lại ảnh</button>}
  </section>;
  const photo = photos[active];
  return <section className="detail-gallery" aria-label="Ảnh sản phẩm" id="gallery">
    <div className="gallery-label"><span>KHÁM PHÁ TỪNG GÓC NHÌN</span><span aria-live="polite">{active + 1} / {photos.length}</span></div>
    <div className={`gallery-stage ${instant ? 'instant' : ''}`} tabIndex="0" role="group" aria-label="Dùng phím mũi tên để đổi ảnh" onKeyDown={keys}
      onTouchStart={event => { touch.current = { x: event.touches[0].clientX, y: event.touches[0].clientY }; }}
      onTouchCancel={() => { touch.current = null; }}
      onTouchEnd={event => { if (!touch.current) return; const dx = event.changedTouches[0].clientX - touch.current.x, dy = event.changedTouches[0].clientY - touch.current.y; if (Math.abs(dx) > 45 && Math.abs(dx) > Math.abs(dy)) change(active + (dx < 0 ? 1 : -1)); touch.current = null; }}>
      {photos.map((item, index) => { const position = (index - active + photos.length) % photos.length; return <button key={item.id} className="gallery-layer" data-slot={position <= 2 ? position : -1} tabIndex={index === active ? 0 : -1} aria-hidden={index !== active} aria-label={`Phóng to ảnh ${item.label}`} onClick={() => index === active ? box.current.showModal() : change(index)}>
        <img src={item.src} alt={item.label} draggable="false" hidden={failed[item.src]} onError={() => imageFailed(item.src)} />{failed[item.src] && <span className="gallery-image-error">Không tải được ảnh này.</span>}
      </button>; })}
    </div>
    <div className="gallery-controls"><button disabled={photos.length < 2} aria-label="Ảnh trước" onClick={event => change(active - 1, event.detail === 0)}>←</button><strong aria-live="polite">{photo.label}</strong><button disabled={photos.length < 2} aria-label="Ảnh tiếp theo" onClick={event => change(active + 1, event.detail === 0)}>→</button><button aria-label="Phóng to ảnh" onClick={() => box.current.showModal()}>⤢</button></div>
    <div className="gallery-thumbs">{photos.map((item, index) => <button key={item.id} aria-label={`Xem ảnh ${item.label}`} aria-pressed={index === active} onClick={event => change(index, event.detail === 0)}><img src={item.src} alt="" hidden={failed[item.src]} onError={() => imageFailed(item.src)} /><span>{item.label}</span></button>)}</div>
    {failed[photo.src] && <button onClick={() => setRetry(value => value + 1)}>Tải lại ảnh</button>}
    <dialog className="product-lightbox" ref={box} aria-label="Ảnh sản phẩm phóng to" onKeyDown={keys} onClick={event => { if (event.target === box.current) box.current.close(); }}>
      <button className="lightbox-close" aria-label="Đóng ảnh phóng to" onClick={() => box.current.close()}>×</button>
      <img src={photo.src} alt={photo.label} hidden={failed[photo.src]} onError={() => imageFailed(photo.src)} />{failed[photo.src] && <p role="status">Không tải được ảnh này.</p>}
      <div><button disabled={photos.length < 2} aria-label="Ảnh trước trong phóng to" onClick={() => change(active - 1)}>←</button><span aria-live="polite">{photo.label} · {active + 1}/{photos.length}</span><button disabled={photos.length < 2} aria-label="Ảnh tiếp theo trong phóng to" onClick={() => change(active + 1)}>→</button></div>
    </dialog>
  </section>;
}
