import ProductThumbnail from './ProductThumbnail';
import { sourceUrl } from '../lib/chat';
import { money } from '../lib/api';

const topics = { shipping: 'Giao hàng', cancellation: 'Hủy đơn', payment: 'Thanh toán' };

export default function ChatSources({ sources, products }) {
  return <div className="chat-sources"><span>Nguồn tra cứu</span>{sources.filter(sourceUrl).map(source => {
    if (source.kind === 'policy') return <a key={`policy-${source.id}`} href={sourceUrl(source)} target="_blank" rel="noopener noreferrer">{topics[source.id]} ↗</a>;
    const product = products.find(item => String(item.id) === String(source.id));
    if (!product) return null;
    return <a className="chat-source-product" key={`product-${source.id}`} href={sourceUrl(source)} aria-label={`Xem chi tiết ${product.name}`}>
      <ProductThumbnail product={product} /><span className="chat-source-info"><span className="chat-source-name">{product.name}<span aria-hidden="true"> ↗</span></span><strong className="chat-source-price">{money(product.price)}</strong><small>{product.stock > 0 ? 'Còn hàng' : 'Tạm hết hàng'}</small></span>
    </a>;
  })}</div>;
}
