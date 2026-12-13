import { DatePipe } from '@angular/common';
import { Component, computed, inject, signal } from '@angular/core';
import { toObservable, toSignal } from '@angular/core/rxjs-interop';
import { MatDialog } from '@angular/material/dialog';
import {
  ArrowDown, BriefcaseBusiness, CarFront, ChevronDown,
  ChevronLeft, ChevronRight, CircleAlert, ClipboardList, Clock3, Globe2, House, LayoutGrid, ListFilter,
  LucideAngularModule, Plus, Search, ShieldCheck, Wallet
} from 'lucide-angular';
import { switchMap } from 'rxjs';
import { ClaimsApi, Filter, load, Row } from './api';
import { ClaimDetail } from './claim-detail';
import { ClaimForm } from './claim-form';
import { currency, StatusChip, statuses, statusLabel } from './ui';

const defaultFilter: Filter = { search: '', market: '', status: '', type: '', priority: '', page: 1 };

@Component({
  selector: 'app-root',
  imports: [DatePipe, LucideAngularModule, StatusChip],
  templateUrl: './workbench.html'
})
export class Workbench {
  private readonly api = inject(ClaimsApi);
  private readonly dialog = inject(MatDialog);
  readonly icon = { ArrowDown, BriefcaseBusiness, CarFront,
    ChevronDown, ChevronLeft, ChevronRight, CircleAlert, ClipboardList, Clock3, Globe2, House, LayoutGrid, ListFilter,
    Plus, Search, ShieldCheck, Wallet };
  readonly today = new Date();
  readonly labels = statusLabel;
  readonly statuses = statuses;
  readonly format = currency;
  readonly filters = signal(defaultFilter);
  readonly exposureOpen = signal(false);
  private readonly version = signal(0);
  private readonly allFilters = computed(() => ({ filters: this.filters(), reload: this.version() }));
  private readonly marketFilter = computed(() => ({ market: this.filters().market, reload: this.version() }),
    { equal: (before, after) => before.market === after.market && before.reload === after.reload });
  readonly markets = toSignal(load(this.api.markets()), { requireSync: true });
  readonly summary = toSignal(toObservable(this.marketFilter).pipe(
    switchMap(({ market }) => load(this.api.summary(market)))
  ), { initialValue: { state: 'loading' } as const });
  readonly claims = toSignal(toObservable(this.allFilters).pipe(
    switchMap(({ filters }) => load(this.api.list(filters)))
  ), { initialValue: { state: 'loading' } as const });
  readonly nav = [
    { label: 'All claims', status: '', priority: '', icon: LayoutGrid },
    { label: 'Submitted', status: 'Submitted', priority: '', icon: ClipboardList },
    { label: 'Under review', status: 'UnderReview', priority: '', icon: Search },
    { label: 'Awaiting repairer', status: 'AwaitingRepairer', priority: '', icon: Clock3 },
    { label: 'High priority', status: '', priority: 'High', icon: CircleAlert }
  ];

  update(key: Exclude<keyof Filter, 'page'>, value: string) {
    this.filters.update(filter => ({ ...filter, [key]: value, page: 1 }));
    if (key === 'market') this.exposureOpen.set(false);
  }
  selectQueue(status: string, priority: string) {
    this.filters.update(filter => ({ ...filter, status, priority, page: 1 }));
  }
  clear() {
    this.filters.update(filter => ({ ...defaultFilter, market: filter.market }));
  }
  page(value: number) { this.filters.update(filter => ({ ...filter, page: value })); }
  reload() { this.version.update(version => version + 1); }
  marketName(code: string): string {
    const markets = this.markets();
    return markets.state === 'ready' ? markets.data.find(market => market.code === code)?.name ?? code : code;
  }
  lastItem(page: number, size: number, total: number) { return Math.min(page * size, total); }
  open(row: Row) {
    this.dialog.open(ClaimDetail, {
      data: { id: row.id, number: row.number }, position: { right: '0', top: '0' },
      height: '100dvh', width: '602px', maxWidth: '100vw', panelClass: 'claim-drawer',
      autoFocus: 'first-heading', ariaLabel: 'Claim ' + row.number
    }).afterClosed().subscribe(() => this.reload());
  }
  create() {
    this.dialog.open(ClaimForm, {
      width: '570px', maxWidth: 'calc(100vw - 24px)', maxHeight: 'calc(100dvh - 24px)',
      autoFocus: 'first-heading', ariaLabel: 'New claim'
    }).afterClosed().subscribe((row: Row | undefined) => {
      if (!row) return;
      this.filters.set({ ...defaultFilter, market: row.market });
      this.reload();
      this.open(row);
    });
  }
}
