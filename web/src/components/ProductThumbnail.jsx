import { useEffect, useState } from 'react';
import { getJson } from '../lib/api';

export default function ProductThumbnail({ product }) {
  const [state, setState] = useState({ id: product.id, status: 'loading', image: null });
  useEffect(() => {
    const controller = new AbortController();
    setState({ id: product.id, status: 'loading', image: null });
    getJson(`products/${product.id}/images`, controller.signal).then(images => {
      if (controller.signal.aborted) return;
      if (!Array.isArray(images)) throw new Error('Invalid images');
      const image = images[0] ?? null;
      if (image && !/^\/images\/products\/[a-f0-9]{32}\.(jpg|png)$/.test(image.url)) throw new Error('Invalid image URL');
      setState({ id: product.id, status: image ? 'ready' : 'empty', image });
    }).catch(() => {
      if (!controller.signal.aborted) setState({ id: product.id, status: 'error', image: null });
    });
    return () => controller.abort();
  }, [product.id]);

  const current = state.id === product.id ? state : { status: 'loading' };
  return <div className="product-visual product-thumbnail" aria-busy={current.status === 'loading'}>
    {current.status === 'ready' ? <img src={current.image.url} alt={current.image.altText?.trim() || product.name} loading="lazy"
      onError={() => setState({ id: product.id, status: 'error', image: null })} />
      : <p className="thumbnail-status">{current.status === 'loading' ? 'Đang tải ảnh…' : current.status === 'empty' ? 'Chưa có ảnh sản phẩm' : 'Chưa tải được ảnh'}</p>}
  </div>;
}
