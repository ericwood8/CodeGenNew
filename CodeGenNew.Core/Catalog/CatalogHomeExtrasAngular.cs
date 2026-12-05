using System.Text.RegularExpressions;
using CodeGenNew.Core.Cart;
using CodeGenNew.Core.Web;

namespace CodeGenNew.Core.Catalog;

/// <summary> The Angular parts the extras of the home add (<c>HomeCarousel</c>, <c>HighlightedPicks</c>, <c>HomeQuickOrder</c>), as standalone components beside the home, the cart and the product page that use them. </summary>
public static class CatalogHomeExtrasAngular
{
    public const string PicksStem = "highlighted-picks";
    public const string PicksClass = "HighlightedPicksComponent";
    public const string PanelStem = "quick-order-panel";
    public const string PanelClass = "QuickOrderPanelComponent";

    /// <summary> The import line of a component that is a sibling folder of the one that uses it. </summary>
    public static string Import(string className, string stem) => $"import {{ {className} }} from '../{stem}/{stem}.component';";

    /// <summary> The members of a component that shows a few tiles of each of its strips at a time. </summary>
    public const string CarouselMembers = """

  private starts: Record<string, number> = {};

  start(label: string): number { return this.starts[label] ?? 0; }

  shown(label: string, tiles: Tile[]): Tile[] { const first = this.start(label); return tiles.slice(first, first + CatalogHomeWindow); }

  hasMore(label: string, tiles: Tile[]): boolean { return this.start(label) + CatalogHomeWindow < tiles.length; }

  move(label: string, tiles: Tile[], step: number): void { this.starts[label] = Math.max(0, Math.min(this.start(label) + step * CatalogHomeWindow, Math.max(0, tiles.length - 1))); }
""";

    public static string WindowLine => $"const CatalogHomeWindow = {CatalogHomeView.CarouselWindow};\n";

    private static readonly Regex StripList = new(@"<ul class=""strip""><li \*ngFor=""let tile of (?<list>[^""]+)"">(?<item>.*?)</li></ul>", RegexOptions.Singleline);

    /// <summary> A strip of the home made of tiles, with Previous and Next buttons and a few tiles at a time. The label is the strip's name, a quoted text or an expression. </summary>
    public static string Carousel(string strip, string labelExpression) => StripList.Replace(strip, match =>
    {
        string list = match.Groups["list"].Value;
        return $"<div class=\"carousel\"><button type=\"button\" [attr.aria-label]=\"'{CatalogHomeView.PreviousWord} ' + {labelExpression}\" [disabled]=\"start({labelExpression}) === 0\" (click)=\"move({labelExpression}, {list}, -1)\">&lsaquo;</button>"
            + $"<ul class=\"strip\"><li *ngFor=\"let tile of shown({labelExpression}, {list})\">{match.Groups["item"].Value}</li></ul>"
            + $"<button type=\"button\" [attr.aria-label]=\"'{CatalogHomeView.NextWord} ' + {labelExpression}\" [disabled]=\"!hasMore({labelExpression}, {list})\" (click)=\"move({labelExpression}, {list}, 1)\">&rsaquo;</button></div>";
    });

    /// <summary> The label expression of a strip of the home: the heading in its aria-label. </summary>
    public static string LabelOf(string strip)
    {
        var named = Regex.Match(strip, @"\[attr\.aria-label\]=""(?<expression>[^""]+)""");
        if (named.Success)
            return named.Groups["expression"].Value;
        var fixedLabel = Regex.Match(strip, @"aria-label=""(?<text>[^""]+)""");
        return "'" + fixedLabel.Groups["text"].Value.Replace("'", "\\'") + "'";
    }

    private static string TileItem(CatalogHomeView v) =>
        "<ng-container *ngIf=\"safeLink(tile.picture)\"><img [src]=\"safeLink(tile.picture)\" [alt]=\"tile.title ?? ''\" width=\"64\" /></ng-container><a [href]=\"address(tile)\">{{ tile.title ?? tile.code }}</a><span *ngIf=\"tile.maker\"> {{ tile.maker }}</span>"
        + (v.Availability ? "<span *ngIf=\"tile.availability\"> ({{ tile.availability }})</span>" : "");

    public static string Picks(CatalogHomeView v, string servicesPath)
    {
        string service = AngularNames.ServiceClass(v.Table.TableName), file = AngularNames.ServiceFile(v.Table.TableName);
        string list = $"<ul class=\"strip\"><li *ngFor=\"let tile of tiles\">{TileItem(v)}</li></ul>";
        if (v.Carousel)
            list = Carousel(list, "'" + CatalogHomeView.PicksLabel + "'");
        return $$$"""
import { ChangeDetectionStrategy, Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { {{{service}}} } from '{{{servicesPath}}}/{{{file}}}';

type Tile = {{{CatalogHomeView.TileOf(v.Availability)}}};
{{{(v.Carousel ? WindowLine : "")}}}
@Component({
  selector: 'app-{{{PicksStem}}}',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks
  standalone: true,
  imports: [CommonModule],
  template: `
<section *ngIf="tiles.length > 0" aria-label="{{{CatalogHomeView.PicksLabel}}}"><h2>{{{CatalogHomeView.PicksLabel}}}</h2>{{{list}}}</section>
`,
})
export class {{{PicksClass}}} implements OnInit {
  tiles: Tile[] = [];

  constructor(private service: {{{service}}}) { }

  ngOnInit(): void {
    this.service.catalogFeatured().subscribe({ next: (found) => { this.tiles = found.products; }, error: () => { this.tiles = []; } });
  }

  /** A picture is shown only when its link is a web address or a path on this site. */
  safeLink(url: string | null): string | null { return url && /^(https?:\/\/|\/)/i.test(url) ? url : null; }

  address(tile: Tile): string {
    return {{{TileAddressOf(v)}}};
  }
{{{(v.Carousel ? CarouselMembers : "")}}}}

""";
    }

    private static string TileAddressOf(CatalogHomeView v) => CatalogHomeAngular.TileAddress(v);

    public static string PicksSpec(CatalogHomeView v) => $$$"""
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { {{{PicksClass}}} } from './{{{PicksStem}}}.component';

describe('{{{PicksClass}}}', () => {
  it('shows the featured products under its heading', async () => {
    await TestBed.configureTestingModule({ imports: [{{{PicksClass}}}], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent({{{PicksClass}}});
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne((r) => r.url.endsWith('/{{{CatalogHomeWords.FeaturedRoute}}}')).flush({{{v.TestFeaturedOf()}}});
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('[aria-label="{{{CatalogHomeView.PicksLabel}}}"]')!.textContent).toContain('Romex 12-2');
  });

  it('shows nothing when the home cannot be read', async () => {
    await TestBed.configureTestingModule({ imports: [{{{PicksClass}}}], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent({{{PicksClass}}});
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne((r) => r.url.endsWith('/{{{CatalogHomeWords.FeaturedRoute}}}')).flush('down', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('section')).toBeNull();
  });
});

""";

    public const string StripsStem = "page-strips";
    public const string StripsClass = "PageStripsComponent";

    /// <summary> The named strips of the home (<c>HomeStrips</c>) as a block of the cart page and the product page. </summary>
    public static string Strips(CatalogHomeView v, string servicesPath)
    {
        string service = AngularNames.ServiceClass(v.Table.TableName), file = AngularNames.ServiceFile(v.Table.TableName);
        string list = $"<ul class=\"strip\"><li *ngFor=\"let tile of strip.products\">{TileItem(v)}</li></ul>";
        if (v.Carousel)
            list = Carousel(list, "strip.name");
        return $$$"""
import { ChangeDetectionStrategy, Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
import { {{{service}}} } from '{{{servicesPath}}}/{{{file}}}';

type Tile = {{{CatalogHomeView.TileOf(v.Availability)}}};
{{{(v.Carousel ? WindowLine : "")}}}
@Component({
  selector: 'app-{{{StripsStem}}}',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks
  standalone: true,
  imports: [CommonModule],
  template: `
<ng-container *ngFor="let strip of strips"><section *ngIf="strip.products.length > 0" [attr.aria-label]="strip.name"><h2>{{ strip.name }}</h2>{{{list}}}</section></ng-container>
`,
})
export class {{{StripsClass}}} implements OnInit {
  strips: { name: string; products: Tile[] }[] = [];

  constructor(private service: {{{service}}}) { }

  ngOnInit(): void {
    this.service.catalogFeatured().subscribe({ next: (found) => { this.strips = found.strips; }, error: () => { this.strips = []; } });
  }

  /** A picture is shown only when its link is a web address or a path on this site. */
  safeLink(url: string | null): string | null { return url && /^(https?:\/\/|\/)/i.test(url) ? url : null; }

  address(tile: Tile): string {
    return {{{TileAddressOf(v)}}};
  }
{{{(v.Carousel ? CarouselMembers : "")}}}}

""";
    }

    public static string StripsSpec(CatalogHomeView v) => $$$"""
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { {{{StripsClass}}} } from './{{{StripsStem}}}.component';

describe('{{{StripsClass}}}', () => {
  it('shows the named strips of the home', async () => {
    await TestBed.configureTestingModule({ imports: [{{{StripsClass}}}], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent({{{StripsClass}}});
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne((r) => r.url.endsWith('/{{{CatalogHomeWords.FeaturedRoute}}}')).flush({{{v.TestFeaturedOf()}}});
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('[aria-label="{{{v.FirstStripLabel}}}"]')!.textContent).toContain('Romex 12-2');
  });

  it('shows nothing when the home cannot be read', async () => {
    await TestBed.configureTestingModule({ imports: [{{{StripsClass}}}], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent({{{StripsClass}}});
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne((r) => r.url.endsWith('/{{{CatalogHomeWords.FeaturedRoute}}}')).flush('down', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('section')).toBeNull();
  });
});

""";

    /// <summary> The quick order panel; with availability on the home, each line says whether its product is in stock, from the product list the shop already answers. </summary>
    public static string Panel(CatalogHomeView? v = null, string servicesPath = "")
    {
        bool says = v is { Availability: true };
        string service = says ? AngularNames.ServiceClass(v!.Table.TableName) : "", file = says ? AngularNames.ServiceFile(v!.Table.TableName) : "";
        return $$$"""
import { ChangeDetectionStrategy, Component } from '@angular/core';
import { CommonModule } from '@angular/common';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
{{{(says ? $"import {{ {service} }} from '{servicesPath}/{file}';\n" : "")}}}
interface QuickRow { id: number; number: string; quantity: string }

const storeKey = 'quickOrderRows';

@Component({
  selector: 'app-{{{PanelStem}}}',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside event handlers
  standalone: true,
  imports: [CommonModule, FormsModule, RouterLink],
  template: `
<section aria-label="{{{CatalogHomeView.PanelLabel}}}">
  <h2>{{{CatalogHomeView.PanelLabel}}}</h2>
  <p>
    <label>{{{CatalogHomeView.PanelNumber}}} <input [(ngModel)]="number" /></label>
    <label>{{{CatalogHomeView.PanelQuantity}}} <input type="number" min="0" [(ngModel)]="quantity" /></label>
    <button type="button" [disabled]="!number.trim()" (click)="add()">{{{CatalogHomeView.PanelAdd}}}</button>
  </p>
  <ul>
    <li *ngFor="let row of rows">{{ row.number }} x {{ row.quantity }}{{{(says ? "<span *ngIf=\"answers[row.number.toLowerCase()]\"> ({{ answers[row.number.toLowerCase()] }})</span>" : "")}}} <button type="button" [attr.aria-label]="'{{{CatalogHomeView.PanelRemove}}} ' + row.number" (click)="remove(row)">{{{CatalogHomeView.PanelRemove}}}</button></li>
  </ul>
  <p><a routerLink="/{{{CartScreens.QuickPath}}}">{{{CatalogHomeView.AdvancedLabel}}}</a></p>
</section>
`,
})
export class {{{PanelClass}}} {
  rows: QuickRow[] = QuickOrderPanelComponent.stored();
  number = '';
  quantity = '1';{{{(says ? SaysMembers(service) : "")}}}

  private static stored(): QuickRow[] {
    try { return JSON.parse(localStorage.getItem(storeKey) ?? '[]') as QuickRow[]; } catch { return []; }
  }

  private keep(): void {
    try { localStorage.setItem(storeKey, JSON.stringify(this.rows)); } catch { /* storage unavailable: the list is not kept */ }
  }

  add(): void {
    if (!this.number.trim()) return;
    this.rows = [...this.rows, { id: Math.max(0, ...this.rows.map((r) => r.id)) + 1, number: this.number.trim(), quantity: this.quantity }];
    this.number = '';
    this.quantity = '1';
    this.keep();{{{(says ? "\n    this.look();" : "")}}}
  }

  remove(row: QuickRow): void {
    this.rows = this.rows.filter((r) => r.id !== row.id);
    this.keep();
  }
}

""";
    }

    private static string SaysMembers(string service) => $$$"""

  answers: Record<string, string> = {};

  constructor(private service: {{{service}}}) { this.look(); }

  private look(): void {
    for (const row of this.rows) {
      const key = row.number.toLowerCase();
      if (this.answers[key] !== undefined) continue;
      this.answers[key] = '';
      this.service.catalogNarrow(row.number, [], 1).subscribe({
        next: (page) => { this.answers[key] = (page.items as { code: string | null; availability?: string | null }[]).find((item) => (item.code ?? '').toLowerCase() === key)?.availability ?? ''; },
        error: () => { },
      });
    }
  }
""";

    private static string SaysSpec(string providers) => $$$"""

  it('says whether the product of a line is in stock', async () => {
    await TestBed.configureTestingModule({ imports: [{{{PanelClass}}}], providers: [{{{providers}}}] }).compileComponents();
    const fixture = TestBed.createComponent({{{PanelClass}}});
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    fixture.componentInstance.number = 'nm-b-12/2';
    fixture.componentInstance.add();
    http.expectOne((r) => r.url.includes('/{{{CatalogPlan.NarrowRoute}}}') && r.params.get('q') === 'nm-b-12/2').flush({ items: [{ code: 'NM-B-12/2', availability: 'In Stock' }, { code: 'NM-B-12/22', availability: 'Call for Availability' }] });
    fixture.detectChanges();
    const text = (fixture.nativeElement as HTMLElement).textContent;
    expect(text).toContain('(In Stock)');
    expect(text).not.toContain('Call for Availability');
  });

""";

    public static string PanelSpec(CatalogHomeView? v = null)
    {
        bool says = v is { Availability: true };
        string providers = says ? "provideRouter([]), provideHttpClient(), provideHttpClientTesting()" : "provideRouter([])";
        return PanelSpecText(says, providers);
    }

    private static string PanelSpecText(bool says, string providers) => $$$"""
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
{{{(says ? "import { provideHttpClient } from '@angular/common/http';\nimport { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';\n" : "")}}}
import { {{{PanelClass}}} } from './{{{PanelStem}}}.component';

describe('{{{PanelClass}}}', () => {
  afterEach(() => localStorage.clear());
{{{(says ? SaysSpec(providers) : "")}}}
  it('adds a line to the list of the quick order page and removes it again', async () => {
    await TestBed.configureTestingModule({ imports: [{{{PanelClass}}}], providers: [{{{providers}}}] }).compileComponents();
    const fixture = TestBed.createComponent({{{PanelClass}}});
    const panel = fixture.componentInstance;
    fixture.detectChanges();
    panel.number = 'NM-B-12/2';
    panel.quantity = '3';
    panel.add();
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.textContent).toContain('NM-B-12/2 x 3');
    const saved = JSON.parse(localStorage.getItem('quickOrderRows')!)[0];
    expect(saved.number).toBe('NM-B-12/2');
    expect(saved.quantity).toBe('3');
    panel.remove(panel.rows[0]);
    fixture.detectChanges();
    expect(root.textContent).not.toContain('NM-B-12/2 x 3');
  });

  it('links to the quick order page', async () => {
    await TestBed.configureTestingModule({ imports: [{{{PanelClass}}}], providers: [{{{providers}}}] }).compileComponents();
    const fixture = TestBed.createComponent({{{PanelClass}}});
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).querySelector('a')!.getAttribute('href')).toBe('/{{{CartScreens.QuickPath}}}');
  });
});

""";
}
