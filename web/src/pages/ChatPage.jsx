import { useEffect, useRef, useState } from 'react';
import { useSession } from '../lib/auth';
import { sendChat } from '../lib/chat';
import ChatSources from '../components/ChatSources';
import '../chat.css';

const suggestions = ['Tìm bàn phím dưới 2 triệu', 'Có bàn phím Bluetooth không?', 'Chính sách giao hàng thế nào?'];

export default function ChatPage({ embedded = false }) {
  const ContentTag = embedded ? 'div' : 'main';
  const session = useSession();
  const [messages, setMessages] = useState([]), [draft, setDraft] = useState('');
  const [pending, setPending] = useState(''), [error, setError] = useState('');
  const [until, setUntil] = useState(0), [now, setNow] = useState(Date.now());
  const lock = useRef(false), active = useRef(null), textarea = useRef(null), end = useRef(null);
  const searchContext = useRef(null);
  const remaining = Math.max(0, Math.ceil((until - now) / 1000));
  useEffect(() => { if (!embedded) document.title = 'Tư vấn bàn phím | ShopFlow'; }, [embedded]);
  useEffect(() => {
    setMessages([]); setDraft(''); setError(''); setPending(''); setUntil(0); lock.current = false;
    searchContext.current = null;
    return () => { active.current?.abort(); active.current = null; };
  }, [session?.accessToken]);
  useEffect(() => {
    if (!until) return;
    const timer = setInterval(() => setNow(Date.now()), 1000);
    return () => clearInterval(timer);
  }, [until]);
  useEffect(() => { if (messages.length || pending) end.current?.scrollIntoView({ block: 'nearest', behavior: 'instant' }); }, [messages, pending]);

  async function submit(event) {
    event.preventDefault();
    const message = draft.trim();
    if (lock.current || remaining || !message || message.length > 2000) return;
    lock.current = true; setPending(message); setError('');
    const controller = new AbortController(); active.current = controller;
    const timer = setTimeout(() => controller.abort('timeout'), 25000);
    try {
      const history = messages.slice(-6).map(item => ({ role: item.role, content: item.content.slice(0, 2000) }));
      const result = await sendChat(message, history, controller.signal, searchContext.current);
      if (active.current !== controller || controller.signal.aborted) return;
      searchContext.current = result.searchContext ?? null;
      // IDs chỉ giúp câu hỏi tiếp nối; backend vẫn tra lại trong request mới.
      const context = (result.products.length ? 'Sản phẩm đã hiển thị: ' + result.products.map(p => `ID ${p.id}: ${p.name}`).join('; ') + '\n' : '') + result.answer;
      setMessages(old => [...old, { role: 'user', content: message }, { role: 'assistant', content: context.slice(0, 2000), result }]);
      setDraft('');
    } catch (failure) {
      if (active.current !== controller) return;
      if (controller.signal.reason === 'timeout') setError('Đã hết thời gian chờ. Lượt chat có thể đã được tính; không có yêu cầu nào được tự gửi lại.');
      else if (failure.name !== 'AbortError') {
        setError(failure.status || failure.message !== 'Failed to fetch' ? failure.message : 'Mất kết nối. Lượt chat có thể đã được tính; hãy kiểm tra kết nối trước khi gửi lại.');
        if (failure.retryAfter) { setUntil(Date.now() + failure.retryAfter * 1000); setNow(Date.now()); }
      }
    } finally {
      clearTimeout(timer);
      if (active.current === controller) { active.current = null; lock.current = false; setPending(''); textarea.current?.focus(); }
    }
  }

  return <div className="chat-shell"><header className="chat-header"><a href="/" className="brand" aria-label="ShopFlow — Trang chủ"><img src="/favicon.svg" alt="" /><span>SHOP<span>FLOW</span><i /></span></a><nav><a href="/catalog">Xem bàn phím</a><a href="/account">Tài khoản</a></nav></header>
    <ContentTag id={embedded ? undefined : "main"} className="chat-page" tabIndex="-1"><div className="chat-heading"><div><span className="chat-eyebrow">SHOPFLOW / TƯ VẤN</span><h1>Tìm chiếc bàn phím<br />hợp với bạn.</h1><p>Hỏi về bàn phím hoặc chính sách cửa hàng.</p></div><span className="chat-label">Trợ lý AI · Chỉ tra cứu</span></div>
      {!session ? <section className="chat-access"><h2>Đăng nhập để bắt đầu</h2><p>Hội thoại chỉ giữ trong lần mở trang này.</p><a href="/login?next=%2Fchat">Đăng nhập</a></section>
        : session.user.role !== 'Customer' ? <section className="chat-access"><h2>Dành cho khách hàng</h2><p>Hãy dùng tài khoản Customer để trò chuyện.</p><a href="/account">Về tài khoản</a></section>
        : <div className="chat-workspace"><aside className="chat-guide"><h2>Bắt đầu từ điều bạn cần.</h2><p>Ngân sách, cảm giác gõ hay một góc bàn gọn hơn.</p><div className="chat-suggestions">{suggestions.map(text => <button key={text} disabled={!!pending} onClick={() => { setDraft(text); textarea.current?.focus(); }}>{text}<span aria-hidden="true">↗</span></button>)}</div><p className="chat-privacy">Không nhập mật khẩu, địa chỉ hay thông tin riêng tư. Trợ lý không đặt hoặc hủy đơn.</p><p className="chat-limits">5 lượt mỗi phút · 30 lượt mỗi ngày UTC. <br />Tải lại trang hoặc đăng xuất sẽ xóa hội thoại.</p></aside>
          <section className="chat-conversation" aria-label="Hội thoại"><div className="chat-toolbar"><span>Cuộc trò chuyện</span><button disabled={!!pending || !messages.length} onClick={() => { if (window.confirm('Xóa hội thoại trên trang này?')) { searchContext.current = null; setMessages([]); setError(''); textarea.current?.focus(); } }}>Xóa hội thoại</button></div>
            <div className="chat-log" role="log" aria-live="polite" aria-relevant="additions text">{!messages.length && !pending && <div className="chat-empty"><span aria-hidden="true">↗</span><h2>Bạn đang tìm gì?</h2><p>Cho mình một khoảng giá hoặc tính năng bạn cần. Mình sẽ tra cứu catalog hiện tại.</p></div>}
              {messages.map((item, index) => <article key={index} className={`chat-message chat-${item.role}`}><strong>{item.role === 'user' ? 'Bạn' : 'ShopFlow'}</strong><p>{item.result?.answer ?? item.content}</p>{item.result && <>{item.result.sources.length > 0 && <ChatSources sources={item.result.sources} products={item.result.products} />}<small className="chat-meta">Dữ liệu lúc {new Date(item.result.dataAsOf).toLocaleString('vi-VN')}. Giá và tồn kho có thể thay đổi.</small><details className="chat-trace"><summary>Mã hỗ trợ</summary><code>{item.result.traceId}</code></details></>}</article>)}
              {pending && <><article className="chat-message chat-user"><strong>Bạn</strong><p>{pending}</p></article><p className="chat-loading" role="status">Đang tra cứu catalog và chính sách…</p></>}<div ref={end} />
            </div>
            <form className="chat-composer" onSubmit={submit}>{embedded && <p className="chat-privacy-inline">Chỉ tra cứu bàn phím và chính sách. Không nhập thông tin riêng tư.</p>}{error && <p role="alert" className="chat-error">{error}</p>}{remaining > 0 && <p className="chat-wait">Có thể gửi tiếp sau {remaining} giây.</p>}<label htmlFor="chat-message">Câu hỏi của bạn</label><textarea id="chat-message" ref={textarea} value={draft} onChange={event => setDraft(event.target.value)} maxLength={2000} rows={3} disabled={!!pending} placeholder="Ví dụ: Bàn phím không dây dưới 2 triệu…" aria-describedby="chat-counter" /><div className="chat-compose-actions"><small id="chat-counter">{draft.length}/2000 · Enter để xuống dòng</small><button type="submit" disabled={!!pending || !!remaining || !draft.trim()}>{pending ? 'Đang tra cứu…' : 'Gửi câu hỏi ↗'}</button></div></form>
          </section></div>}
    </ContentTag></div>;
}
