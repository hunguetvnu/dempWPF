/**
 * Nhận FlatBuffer binary từ WPF qua WebView2.
 *
 * Ưu tiên: `sharedbufferreceived` (zero-copy, Edge WebView2 ≥ 1.0.1901).
 * Fallback: `message` với payload base64 — khi build WPF cũ không có SharedBuffer.
 */
import { Observable, Subject } from 'rxjs';

export interface WebViewApi {
  addEventListener(type: 'sharedbufferreceived', listener: (e: SharedBufferReceivedEvent) => void): void;
  addEventListener(type: 'message', listener: (e: WebMessageEvent) => void): void;
  removeEventListener(type: string, listener: (e: any) => void): void;
  postMessage?(msg: unknown): void;
}

export interface SharedBufferReceivedEvent {
  getBuffer(): ArrayBuffer;
  additionalData?: { kind?: string; schema?: string; version?: number };
}

export interface WebMessageEvent {
  data: { kind?: string; payload?: string };
}

declare global {
  interface Window {
    chrome?: { webview?: WebViewApi };
  }
}

/** Dữ liệu FlatBuffer nhận được từ WPF. */
export interface ChartBinary {
  buffer: ArrayBuffer;
  receivedAt: number;
}

/**
 * Lắng WPF → emit buffer.
 * Dùng từ LineChartComponent.
 */
export class WebViewBridge {
  private readonly subject = new Subject<ChartBinary>();
  private attached = false;

  readonly buffers$: Observable<ChartBinary> = this.subject.asObservable();

  attach(): void {
    if (this.attached) return;
    const api = window.chrome?.webview;
    if (!api) {
      console.warn('[bridge] window.chrome.webview không có — đang chạy ngoài WebView2?');
      return;
    }

    api.addEventListener('sharedbufferreceived', (e) => {
      try {
        const ab = e.getBuffer();
        this.subject.next({ buffer: ab, receivedAt: performance.now() });
      } catch (err) {
        console.error('[bridge] sharedbufferreceived lỗi', err);
      }
    });

    api.addEventListener('message', (e) => {
      try {
        const d = e.data;
        if (d?.kind === 'chart.fb' && typeof d.payload === 'string') {
          const bin = base64ToArrayBuffer(d.payload);
          this.subject.next({ buffer: bin, receivedAt: performance.now() });
        }
      } catch (err) {
        console.error('[bridge] message lỗi', err);
      }
    });

    this.attached = true;
    console.info('[bridge] attached.');
  }
}

function base64ToArrayBuffer(b64: string): ArrayBuffer {
  const bin = atob(b64);
  const len = bin.length;
  const bytes = new Uint8Array(len);
  for (let i = 0; i < len; i++) bytes[i] = bin.charCodeAt(i);
  return bytes.buffer;
}
