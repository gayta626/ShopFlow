import { useEffect, useRef, useState } from 'react';
import ChatPage from '../pages/ChatPage';

export default function ChatWidget() {
  const [open, setOpen] = useState(false), [started, setStarted] = useState(false);
  const launcher = useRef(null), closeButton = useRef(null);
  function close() { setOpen(false); launcher.current?.focus(); }
  useEffect(() => { if (open) closeButton.current?.focus(); }, [open]);
  return <div className="chat-widget" onKeyDown={event => { if (open && event.key === 'Escape') { event.stopPropagation(); close(); } }}>
    {started && <section id="shopflow-chat-panel" className="chat-widget-panel" role="dialog" aria-labelledby="chat-widget-title" hidden={!open}>
      <header className="chat-widget-bar"><div><strong id="chat-widget-title">Tư vấn bàn phím</strong><span>ShopFlow · Trợ lý AI</span></div><button ref={closeButton} type="button" onClick={close} aria-label="Đóng hộp chat">×</button></header>
      <ChatPage embedded />
    </section>}
    <button ref={launcher} type="button" className="chat-launcher" aria-expanded={open} aria-controls={started ? 'shopflow-chat-panel' : undefined}
      onClick={() => { if (open) close(); else { setStarted(true); setOpen(true); } }}>{open ? 'Thu gọn chat' : 'Tư vấn bàn phím ↗'}</button>
  </div>;
}
