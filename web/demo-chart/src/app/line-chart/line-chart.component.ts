import {
  AfterViewInit, ChangeDetectionStrategy, Component, ElementRef,
  OnDestroy, ViewChild, signal
} from '@angular/core';
import { DecimalPipe } from '@angular/common';
import { Subscription } from 'rxjs';
import uPlot from 'uplot';

import * as flatbuffers from 'flatbuffers';
import { ChartMessage } from '../flatbuffers/demo-wpf/schema/chart-message';
import { Series } from '../flatbuffers/demo-wpf/schema/series';

import { WebViewBridge, ChartBinary } from '../bridge/webview-bridge';

@Component({
  selector: 'app-line-chart',
  standalone: true,
  imports: [DecimalPipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    <div class="meta">
      <span>Series: <b>{{ seriesCount() }}</b></span>
      <span>Points/series: <b>{{ renderedPoints() | number }}</b>
        @if (rawPoints() !== renderedPoints()) {
          <small>(stride-sampled from {{ rawPoints() | number }})</small>
        }
      </span>
      <span>Parse: {{ parseMs() | number: '1.0-0' }} ms</span>
      <span>Downsample: {{ dsMs() | number: '1.0-0' }} ms</span>
      <span>Render: {{ renderMs() | number: '1.0-0' }} ms</span>
    </div>
    <div class="canvas-host" #host></div>
  `,
  styles: [`
    :host {
      display: flex; flex-direction: column; height: 100%;
      color: #e6e6e6; font-family: "Segoe UI", Roboto, system-ui, sans-serif;
    }
    .meta {
      display: flex; gap: 18px; padding: 6px 14px;
      background: #222428; border-bottom: 1px solid #3a3b3f;
      font-size: 12px; color: #b8b8b8;
    }
    .canvas-host { flex: 1 1 auto; min-height: 0; position: relative; }
    /* uPlot DOM được render bên trong — không scope được; dùng ::ng-deep */
    .canvas-host ::ng-deep .uplot { position: absolute; inset: 0; }
  `],
})
export class LineChartComponent implements AfterViewInit, OnDestroy {
  @ViewChild('host', { static: true }) host!: ElementRef<HTMLDivElement>;

  readonly seriesCount = signal(0);
  readonly rawPoints = signal(0);
  readonly renderedPoints = signal(0);
  readonly parseMs = signal(0);
  readonly dsMs = signal(0);
  readonly renderMs = signal(0);

  private plot?: uPlot;
  private plotSeriesCount = 0;
  private sub?: Subscription;
  private bridge = new WebViewBridge();
  private resizeObs?: ResizeObserver;

  // Palette cho multi-series line
  private static readonly PALETTE = [
    '#4f9dde', '#f07a7a', '#6fcf97', '#f2c94c',
    '#bb86fc', '#ff8a65', '#4dd0e1', '#ba68c8',
  ];

  ngAfterViewInit(): void {
    // Chờ browser layout xong rồi mới tạo plot (clientWidth/Height lúc ngAfterViewInit có thể 0)
    requestAnimationFrame(() => {
      this.buildPlot(1);
      this.bridge.attach();
      this.sub = this.bridge.buffers$.subscribe((chunk) => this.onBinary(chunk));

      this.resizeObs = new ResizeObserver(() => {
        const el = this.host.nativeElement;
        const w = el.clientWidth, h = el.clientHeight;
        if (w > 0 && h > 0) this.plot?.setSize({ width: w, height: h });
      });
      this.resizeObs.observe(this.host.nativeElement);
    });
  }

  ngOnDestroy(): void {
    this.sub?.unsubscribe();
    this.resizeObs?.disconnect();
    this.plot?.destroy();
  }

  /**
   * Tạo (hoặc re-create) plot với số lượng series chỉ định.
   * Gọi ban đầu với 1 series; gọi lại khi series count thay đổi.
   * uPlot không cho thêm/bớt series dynamic — phải destroy + create.
   */
  private buildPlot(nSeries: number): void {
    const el = this.host.nativeElement;
    if (this.plot) { this.plot.destroy(); this.plot = undefined; }

    const seriesOpts: uPlot.Series[] = [{}];
    for (let i = 0; i < nSeries; i++) {
      seriesOpts.push({
        label: `series-${i + 1}`,
        stroke: LineChartComponent.PALETTE[i % LineChartComponent.PALETTE.length],
        width: 2,
        points: { show: false },
      });
    }

    const opts: uPlot.Options = {
      width: el.clientWidth || 800,
      height: el.clientHeight || 400,
      pxAlign: false,
      cursor: { drag: { x: true, y: false, uni: 50 } },
      scales: { x: { time: false } },
      axes: [
        { stroke: '#8a8a8a', grid: { stroke: '#2e2f33' }, ticks: { stroke: '#444' } },
        { stroke: '#8a8a8a', grid: { stroke: '#2e2f33' }, ticks: { stroke: '#444' } },
      ],
      series: seriesOpts,
    };

    // uPlot expects AlignedData = [xs, ys1, ys2, ...]
    const emptyData: any = new Array(nSeries + 1).fill([]);
    this.plot = new uPlot(opts, emptyData, el);
    this.plotSeriesCount = nSeries;
    console.info('[chart] plot built', { nSeries, w: opts.width, h: opts.height });
  }

  private onBinary(chunk: ChartBinary): void {
    const tParseStart = performance.now();
    const bb = new flatbuffers.ByteBuffer(new Uint8Array(chunk.buffer));
    const msg = ChartMessage.getRootAsChartMessage(bb);

    const sCount = msg.seriesLength();
    if (sCount === 0) return;

    // Re-build plot nếu số series thay đổi (uPlot không add/remove dynamic)
    if (sCount !== this.plotSeriesCount) {
      this.buildPlot(sCount);
    }

    // Parse tất cả series. Giả định mọi series có cùng X (ChartDataService gen đều 0..n-1)
    // uPlot AlignedData = [xs, ys1, ys2, ...] — chia sẻ X chung.
    const first = msg.series(0, new Series())!;
    const n = first.pointsLength();

    const xs = new Float64Array(n);
    for (let i = 0; i < n; i++) xs[i] = first.points(i)!.x();

    const ysArr: Float64Array[] = new Array(sCount);
    for (let s = 0; s < sCount; s++) {
      const ser = msg.series(s, new Series())!;
      const ys = new Float64Array(n);
      for (let i = 0; i < n; i++) ys[i] = ser.points(i)!.y();
      ysArr[s] = ys;
    }
    const tParseEnd = performance.now();

    // Render FULL points vào uPlot (canvas handle >1M OK).
    // Nếu vượt ngưỡng: stride-based uniform sample — giữ X alignment cho mọi series.
    // (LTTB shape-preserving không dùng ở đây vì mỗi series sẽ pick indices khác → X mismatch.)
    const el = this.host.nativeElement;
    const SAMPLE_THRESHOLD = 3_000_000;
    let dx: Float64Array, dys: Float64Array[];
    if (n > SAMPLE_THRESHOLD) {
      const stride = Math.ceil(n / SAMPLE_THRESHOLD);
      const outN = Math.ceil(n / stride);
      dx = new Float64Array(outN);
      for (let i = 0, j = 0; i < n; i += stride, j++) dx[j] = xs[i];
      dys = ysArr.map(ys => {
        const o = new Float64Array(outN);
        for (let i = 0, j = 0; i < n; i += stride, j++) o[j] = ys[i];
        return o;
      });
    } else {
      dx = xs; dys = ysArr;
    }
    const tDsEnd = performance.now();

    // Đảm bảo plot có size hiện tại (ResizeObserver có thể miss initial layout trong WebView2)
    if (this.plot && el.clientWidth > 0 && el.clientHeight > 0) {
      this.plot.setSize({ width: el.clientWidth, height: el.clientHeight });
    }

    // Update plot — AlignedData [xs, ys1, ys2, ...]
    const aligned: any = [dx, ...dys];
    this.plot!.setData(aligned);
    const tRenderEnd = performance.now();
    console.info('[chart] setData', {
      sCount, n, rendered: dx.length,
      plotW: (this.plot as any)?.width, plotH: (this.plot as any)?.height,
    });

    this.seriesCount.set(sCount);
    this.rawPoints.set(n);
    this.renderedPoints.set(dx.length);
    this.parseMs.set(tParseEnd - tParseStart);
    this.dsMs.set(tDsEnd - tParseEnd);
    this.renderMs.set(tRenderEnd - tDsEnd);
  }

  /** LTTB inline — giữ n xuống threshold điểm, bảo tồn shape. (Unused hiện tại; reserve cho single-series zoom detail.) */
  private lttb(xs: Float64Array, ys: Float64Array, threshold: number): [Float64Array, Float64Array] {
    const n = xs.length;
    if (threshold >= n || threshold <= 2) return [xs, ys];

    const outX = new Float64Array(threshold);
    const outY = new Float64Array(threshold);
    let outIdx = 0;
    outX[outIdx] = xs[0]; outY[outIdx++] = ys[0];

    const every = (n - 2) / (threshold - 2);
    let a = 0;

    for (let i = 0; i < threshold - 2; i++) {
      const avgRangeStart = Math.floor((i + 1) * every) + 1;
      let avgRangeEnd = Math.floor((i + 2) * every) + 1;
      if (avgRangeEnd >= n) avgRangeEnd = n;
      const avgLen = avgRangeEnd - avgRangeStart;
      let avgX = 0, avgY = 0;
      for (let j = avgRangeStart; j < avgRangeEnd; j++) { avgX += xs[j]; avgY += ys[j]; }
      avgX /= avgLen; avgY /= avgLen;

      const rangeOffs = Math.floor(i * every) + 1;
      const rangeTo   = Math.floor((i + 1) * every) + 1;
      const pAX = xs[a], pAY = ys[a];
      let maxArea = -1, nextA = rangeOffs;

      for (let j = rangeOffs; j < rangeTo; j++) {
        const area = Math.abs((pAX - avgX) * (ys[j] - pAY) - (pAX - xs[j]) * (avgY - pAY)) * 0.5;
        if (area > maxArea) { maxArea = area; nextA = j; }
      }
      outX[outIdx] = xs[nextA]; outY[outIdx++] = ys[nextA];
      a = nextA;
    }

    outX[outIdx] = xs[n - 1]; outY[outIdx++] = ys[n - 1];
    return [outX.subarray(0, outIdx), outY.subarray(0, outIdx)];
  }
}
