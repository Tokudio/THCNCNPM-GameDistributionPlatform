import { DatePipe } from '@angular/common';
import { ChangeDetectionStrategy, Component, computed, effect, inject, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { BehaviorSubject } from 'rxjs';
import { AdminPendingStore } from '../../../core/services/admin-pending.store';
import { AdminService } from '../../../core/services/admin.service';
import { formatMoney, minorUnits } from '../../store/store-presentation';
import { loadAdminData } from '../admin-data';
import { orderStatusLabel, orderStatusTone } from '../admin-presentation';

@Component({
  imports: [DatePipe, RouterLink],
  templateUrl: './dashboard.html',
  styleUrl: './dashboard.scss',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class Dashboard {
  private readonly api = inject(AdminService);
  private readonly pendingStore = inject(AdminPendingStore);
  private readonly daysSubject = new BehaviorSubject<7 | 30>(7);
  protected readonly selectedDays = signal<7 | 30>(7);
  protected readonly report = loadAdminData(this.daysSubject, days => this.api.dashboard(days));
  protected readonly money = formatMoney;
  protected readonly statusLabel = orderStatusLabel;
  protected readonly statusTone = orderStatusTone;
  protected readonly selectedCurrency = signal('VND');

  constructor() {
    effect(() => {
      const state = this.report.state();
      if (state.kind === 'ready') {
        this.pendingStore.setCounts({
          pendingTopupsCount: state.data.pendingTopupsCount ?? 0,
          pendingRefundsCount: state.data.pendingRefundsCount ?? 0,
          openSupportConversationsCount: state.data.openSupportConversationsCount ?? 0,
        });
      }
    });
  }

  protected setDays(days: 7 | 30): void {
    if (this.selectedDays() !== days) {
      this.selectedDays.set(days);
      this.daysSubject.next(days);
    }
  }

  protected readonly chart = computed(() => {
    const state = this.report.state();
    if (state.kind !== 'ready') return null;
    const { revenue, dailyRevenue, revenueStartDate, revenueDays } = state.data;
    const totalDays = revenueDays === 30 ? 30 : this.selectedDays();
    const currency = revenue.find(row => row.currency === this.selectedCurrency())?.currency ?? revenue[0]?.currency ?? 'VND';
    const amounts = new Map(dailyRevenue.filter(row => row.currency === currency).map(row => [row.date, row.amount]));
    if (amounts.size === 0) return { currency, totalDays, points: [] };
    const start = new Date(`${revenueStartDate}T00:00:00Z`);
    const days = Array.from({ length: totalDays }, (_, index) => {
      const date = new Date(start);
      date.setUTCDate(start.getUTCDate() + index);
      const isoDate = date.toISOString().slice(0, 10);
      return { date: isoDate, amount: amounts.get(isoDate) ?? '0' };
    });
    const largest = days.reduce((max, day) => minorUnits(day.amount) > max ? minorUnits(day.amount) : max, 1n);
    // Chỉ chuyển tỷ lệ đã thu nhỏ về number để vẽ. Số tiền vẫn giữ nguyên dạng chuỗi và BigInt.
    const points = days.map((day, idx) => ({
      ...day,
      height: Number(minorUnits(day.amount) * 1000n / largest),
      showLabel: totalDays <= 7 || idx % 5 === 0 || idx === totalDays - 1,
    }));
    return { currency, totalDays, points };
  });
}
