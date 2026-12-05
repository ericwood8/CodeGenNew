using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Web;

namespace CodeGenNew.Core.Catalog;

/// <summary> The Angular pieces of the home of the shop (<see cref="CatalogHomeView"/>): the Products menu of the shell, the home with its strips and the manufacturers page, as standalone components with a spec each. </summary>
public static class CatalogHomeAngular
{
    public const string MenuStem = "storefront-menu";
    public const string HomeStem = "storefront-home";
    public const string ManufacturersStem = "storefront-manufacturers";
    public const string MenuClass = "StorefrontMenuComponent";
    public const string HomeClass = "StorefrontHomeComponent";
    public const string ManufacturersClass = "StorefrontManufacturersComponent";

    internal static string TileAddress(CatalogHomeView v)
    {
        if (v.View is { } view)
        {
            string basePath = $"/{view.Route}/{CatalogViewPlan.Segment}";
            return view.ByNumber
                ? $"tile.maker && tile.code ? `{basePath}/${{encodeURIComponent(tile.maker)}}/${{encodeURIComponent(tile.code)}}` : `{basePath}/${{tile.id}}`"
                : $"`{basePath}/${{tile.id}}`";
        }
        return $"`{v.ListAddress}?find=${{encodeURIComponent(tile.code ?? tile.title ?? '')}}`";
    }

    private static string Header(string name, string stem, string imports, string service, string servicePath, string servicesPath) => $$$"""
import { ChangeDetectionStrategy, Component, OnInit } from '@angular/core';
import { CommonModule } from '@angular/common';
{{{imports}}}import { {{{service}}} } from '{{{servicesPath}}}/{{{servicePath}}}';

""";

    public static string Menu(CatalogHomeView v, string servicesPath)
    {
        string service = AngularNames.ServiceClass(v.Table.TableName), file = AngularNames.ServiceFile(v.Table.TableName);
        string list = v.ListAddress;
        return Header(MenuClass, MenuStem, "", service, file, servicesPath) + $$$"""
type MenuAnswer = {{{CatalogHomeView.MenuAnswer}}};

@Component({
  selector: 'app-{{{MenuStem}}}',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks
  standalone: true,
  imports: [CommonModule],
  template: `
<div class="storefront-menu" *ngIf="entries.length > 0">
  <button type="button" [attr.aria-expanded]="open" (click)="open = !open">{{{CatalogHomeView.MenuLabel}}}</button>
  <ul *ngIf="open" aria-label="{{{CatalogHomeView.MenuLabel}}} menu">
    <li *ngFor="let entry of entries">
      <a [href]="'{{{list}}}?category=' + entry.id">{{ entry.name }} ({{ entry.count }})</a>
      <ul>
        <li *ngFor="let child of entry.children"><a [href]="'{{{list}}}?category=' + child.id">{{ child.name }} ({{ child.count }})</a></li>
        <li><a [href]="'{{{list}}}?category=' + entry.id" [attr.aria-label]="'{{{CatalogHomeView.ViewAllCaption}}} ' + entry.name">{{{CatalogHomeView.ViewAllCaption}}}</a></li>
      </ul>
    </li>
  </ul>
</div>
`,
})
export class {{{MenuClass}}} implements OnInit {
  entries: MenuAnswer['categories'] = [];
  open = false;

  constructor(private service: {{{service}}}) { }

  ngOnInit(): void {
    this.service.catalogMenu().subscribe({
      next: (found) => { this.entries = found.categories; },
      error: () => { this.entries = []; }
    });
  }
}

""";
    }

    public static string MenuSpec(CatalogHomeView v) => $$$"""
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { {{{MenuClass}}} } from './{{{MenuStem}}}.component';

describe('{{{MenuClass}}}', () => {
  it('opens the two levels and links View All to the list of the category', async () => {
    await TestBed.configureTestingModule({ imports: [{{{MenuClass}}}], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent({{{MenuClass}}});
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne((r) => r.url.endsWith('/{{{CatalogPlan.CategoriesRoute}}}/{{{CatalogHomeWords.MenuRoute}}}')).flush({{{CatalogHomeView.TestMenu}}});
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    root.querySelector('button')!.click();
    fixture.detectChanges();
    expect(root.textContent).toContain('Steel Conduit (2)');
    expect(root.querySelector('a[aria-label="{{{CatalogHomeView.ViewAllCaption}}} Conduit"]')!.getAttribute('href')).toBe('{{{v.ListAddress}}}?category=2');
  });
});

""";

    public static string Home(CatalogHomeView v, string servicesPath)
    {
        var h = v.Home;
        string service = AngularNames.ServiceClass(v.Table.TableName), file = AngularNames.ServiceFile(v.Table.TableName);
        var strips = new List<string>();
        if (h.FeaturedCategory is not null)
            strips.Add($"  <section *ngIf=\"answer.categories.length > 0\" aria-label=\"{CatalogHomeView.CategoriesLabel}\"><h2>{CatalogHomeView.CategoriesLabel}</h2><ul class=\"strip\"><li *ngFor=\"let category of answer.categories\"><a [href]=\"'{v.ListAddress}?category=' + category.id\">{{{{ category.name }}}}</a></li></ul></section>");
        if (h.HasNamed)
            strips.Add("  <section *ngFor=\"let strip of answer.strips\" [attr.aria-label]=\"strip.name\"><h2>{{ strip.name }}</h2><ul class=\"strip\"><li *ngFor=\"let tile of strip.products\"><ng-container *ngIf=\"safeLink(tile.picture)\"><img [src]=\"safeLink(tile.picture)\" [alt]=\"tile.title ?? ''\" width=\"64\" /></ng-container><a [href]=\"address(tile)\">{{ tile.title ?? tile.code }}</a><span *ngIf=\"tile.maker\"> {{ tile.maker }}</span>" + (v.Availability ? "<span *ngIf=\"tile.availability\"> ({{ tile.availability }})</span>" : "") + "</li></ul></section>");
        if (h.FeaturedProduct is not null && !h.HasNamed)
            strips.Add($"  <section *ngIf=\"answer.products.length > 0\" aria-label=\"{CatalogHomeView.FeaturedLabel}\"><h2>{CatalogHomeView.FeaturedLabel}</h2><ul class=\"strip\"><li *ngFor=\"let tile of answer.products\"><ng-container *ngIf=\"safeLink(tile.picture)\"><img [src]=\"safeLink(tile.picture)\" [alt]=\"tile.title ?? ''\" width=\"64\" /></ng-container><a [href]=\"address(tile)\">{{{{ tile.title ?? tile.code }}}}</a><span *ngIf=\"tile.maker\"> {{{{ tile.maker }}}}</span>{(v.Availability ? "<span *ngIf=\"tile.availability\"> ({{ tile.availability }})</span>" : "")}</li></ul></section>");
        if (h.Popular is not null && !h.HasNamed)
            strips.Add($"  <section *ngIf=\"answer.popular.length > 0\" aria-label=\"{CatalogHomeView.PopularLabel}\"><h2>{CatalogHomeView.PopularLabel}</h2><ul class=\"strip\"><li *ngFor=\"let tile of answer.popular\"><ng-container *ngIf=\"safeLink(tile.picture)\"><img [src]=\"safeLink(tile.picture)\" [alt]=\"tile.title ?? ''\" width=\"64\" /></ng-container><a [href]=\"address(tile)\">{{{{ tile.title ?? tile.code }}}}</a><span *ngIf=\"tile.maker\"> {{{{ tile.maker }}}}</span>{(v.Availability ? "<span *ngIf=\"tile.availability\"> ({{ tile.availability }})</span>" : "")}</li></ul></section>");
        if (v.Carousel)
            strips = strips.Select(strip => CatalogHomeExtrasAngular.Carousel(strip, CatalogHomeExtrasAngular.LabelOf(strip))).ToList();
        string manufacturers = (v.QuickPanel ? $"  <app-{CatalogHomeExtrasAngular.PanelStem}></app-{CatalogHomeExtrasAngular.PanelStem}>\n" : "") + (v.Manufacturers ? $"  <p><a href=\"/{CatalogHomeView.ManufacturersPath}\">{CatalogHomeView.ManufacturersLabel}</a></p>\n" : "");
        return Header(HomeClass, HomeStem, v.QuickPanel ? CatalogHomeExtrasAngular.Import(CatalogHomeExtrasAngular.PanelClass, CatalogHomeExtrasAngular.PanelStem) + "\n" : "", service, file, servicesPath) + $$$"""
type Featured = {{{CatalogHomeView.FeaturedOf(v.Availability, h.HasNamed)}}};
type Tile = {{{CatalogHomeView.TileOf(v.Availability)}}};
{{{(v.Carousel ? CatalogHomeExtrasAngular.WindowLine : "")}}}
@Component({
  selector: 'app-{{{HomeStem}}}',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks
  standalone: true,
  imports: [CommonModule{{{(v.QuickPanel ? ", " + CatalogHomeExtrasAngular.PanelClass : "")}}}],
  template: `
<section aria-label="{{{CatalogHomeView.HomeLabel}}}">
  <h1>{{{CatalogHomeView.HomeLabel}}}</h1>
  <p role="alert" *ngIf="message">{{ message }}</p>
{{{manufacturers}}}  <ng-container *ngIf="answer">
{{{string.Join("\n", strips)}}}
  </ng-container>
</section>
`,
})
export class {{{HomeClass}}} implements OnInit {
  answer: Featured | null = null;
  message = '';

  constructor(private service: {{{service}}}) { }

  ngOnInit(): void {
    this.service.catalogFeatured().subscribe({
      next: (found) => { this.answer = found; },
      error: () => { this.message = '{{{CatalogHomeView.FailedText}}}'; }
    });
  }

  /** A picture is shown only when its link is a web address or a path on this site. */
  safeLink(url: string | null): string | null { return url && /^(https?:\/\/|\/)/i.test(url) ? url : null; }

  address(tile: Tile): string {
    return {{{TileAddress(v)}}};
  }
{{{(v.Carousel ? CatalogHomeExtrasAngular.CarouselMembers : "")}}}}

""";
    }

    public static string HomeSpec(CatalogHomeView v)
    {
        var h = v.Home;
        var checks = new List<string>();
        if (h.FeaturedCategory is not null)
            checks.Add($"    expect(root.querySelector('a[href=\"{v.ListAddress}?category=2\"]')).not.toBeNull();");
        if (h.FeaturedProduct is not null || h.HasNamed)
            checks.Add($"    expect(root.querySelector('[aria-label=\"{v.FirstStripLabel}\"]')!.textContent).toContain('Romex 12-2');");
        if (h.Popular is not null && !h.HasNamed)
            checks.Add($"    expect(root.querySelector('[aria-label=\"{CatalogHomeView.PopularLabel}\"]')!.textContent).toContain('EMT 3/4');");
        string address = v.View is { ByNumber: true } view ? $"/{view.Route}/{CatalogViewPlan.Segment}/Southwire/NM-B-12%2F2" : v.View is { } plain ? $"/{plain.Route}/{CatalogViewPlan.Segment}/2" : $"{v.ListAddress}?find=NM-B-12%2F2";
        if (h.FeaturedProduct is not null || h.HasNamed)
            checks.Add($"    expect(root.querySelector('a[href=\"{address}\"]')).not.toBeNull();");
        return $$$"""
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';{{{(v.QuickPanel ? "\nimport { provideRouter } from '@angular/router';" : "")}}}
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { {{{HomeClass}}} } from './{{{HomeStem}}}.component';

describe('{{{HomeClass}}}', () => {
  it('shows the strips and links each tile to its product', async () => {
    await TestBed.configureTestingModule({ imports: [{{{HomeClass}}}], providers: [provideHttpClient(), provideHttpClientTesting(){{{(v.QuickPanel ? ", provideRouter([])" : "")}}}] }).compileComponents();
    const fixture = TestBed.createComponent({{{HomeClass}}});
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne((r) => r.url.endsWith('/{{{CatalogHomeWords.FeaturedRoute}}}')).flush({{{v.TestFeaturedOf()}}});
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
{{{string.Join("\n", checks)}}}
  });

  it('says so when the home cannot be read', async () => {
    await TestBed.configureTestingModule({ imports: [{{{HomeClass}}}], providers: [provideHttpClient(), provideHttpClientTesting(){{{(v.QuickPanel ? ", provideRouter([])" : "")}}}] }).compileComponents();
    const fixture = TestBed.createComponent({{{HomeClass}}});
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne((r) => r.url.endsWith('/{{{CatalogHomeWords.FeaturedRoute}}}')).flush('down', { status: 500, statusText: 'Server Error' });
    fixture.detectChanges();
    expect((fixture.nativeElement as HTMLElement).textContent).toContain('{{{CatalogHomeView.FailedText}}}');
  });
});

""";
    }

    public static string Manufacturers(CatalogHomeView v, string servicesPath)
    {
        string service = AngularNames.ServiceClass(v.Table.TableName), file = AngularNames.ServiceFile(v.Table.TableName);
        return Header(ManufacturersClass, ManufacturersStem, "import { FormsModule } from '@angular/forms';\n", service, file, servicesPath) + $$$"""
type Makers = {{{CatalogHomeView.MakersAnswer}}};

@Component({
  selector: 'app-{{{ManufacturersStem}}}',
  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks
  standalone: true,
  imports: [CommonModule, FormsModule],
  template: `
<section aria-label="{{{CatalogHomeView.ManufacturersLabel}}}">
  <h1>{{{CatalogHomeView.ManufacturersLabel}}}</h1>
  <input type="search" aria-label="{{{CatalogHomeView.SearchLabel}}}" placeholder="{{{CatalogHomeView.SearchLabel}}}" [ngModel]="text" (ngModelChange)="changeText($event)" />
  <nav aria-label="{{{CatalogHomeView.LettersLabel}}}">
    <button type="button" [attr.aria-pressed]="letter === ''" (click)="choose('')">{{{CatalogHomeView.AllLetters}}}</button>
    <button type="button" *ngFor="let each of answer.letters" [attr.aria-pressed]="letter === each" (click)="choose(each)">{{ each }}</button>
  </nav>
  <p role="alert" *ngIf="message">{{ message }}</p>
  <p *ngIf="!message && answer.items.length === 0">{{{CatalogHomeView.NoneText}}}</p>
  <ul>
    <li *ngFor="let maker of answer.items"><a [href]="'{{{v.MakerAddress}}}' + encode(maker.name)">{{ maker.name }}</a> ({{ maker.count }})</li>
  </ul>
</section>
`,
})
export class {{{ManufacturersClass}}} implements OnInit {
  answer: Makers = { letters: [], items: [] };
  letter = '';
  text = '';
  message = '';

  constructor(private service: {{{service}}}) { }

  ngOnInit(): void { this.load(); }

  encode(name: string): string { return encodeURIComponent(name); }

  choose(letter: string): void { this.letter = letter; this.load(); }

  changeText(text: string): void { this.text = text; this.load(); }

  private load(): void {
    this.service.catalogManufacturers(this.text.trim(), this.letter).subscribe({
      next: (found) => { this.answer = found; this.message = ''; },
      error: () => { this.message = '{{{CatalogHomeView.FailedText}}}'; }
    });
  }
}

""";
    }

    public static string ManufacturersSpec(CatalogHomeView v) => $$"""
import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';

import { {{ManufacturersClass}} } from './{{ManufacturersStem}}.component';

describe('{{ManufacturersClass}}', () => {
  it('lists the manufacturers, links each to its products and asks for a letter', async () => {
    await TestBed.configureTestingModule({ imports: [{{ManufacturersClass}}], providers: [provideHttpClient(), provideHttpClientTesting()] }).compileComponents();
    const fixture = TestBed.createComponent({{ManufacturersClass}});
    const http = TestBed.inject(HttpTestingController);
    fixture.detectChanges();
    http.expectOne((r) => r.url.endsWith('/{{CatalogHomeWords.ManufacturersRoute}}')).flush({{CatalogHomeView.TestMakers}});
    fixture.detectChanges();
    const root = fixture.nativeElement as HTMLElement;
    expect(root.querySelector('a[href="{{v.MakerAddress}}Southwire"]')).not.toBeNull();
    fixture.componentInstance.choose('A');
    http.expectOne((r) => r.url.endsWith('/{{CatalogHomeWords.ManufacturersRoute}}') && r.params.get('{{CatalogHomeWords.LetterParameter}}') === 'A').flush({{CatalogHomeView.TestMakers}});
  });
});

""";
}
