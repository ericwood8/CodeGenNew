using CodeGenNew.Core.Manufacturer;
using CodeGenNew.Core.Naming;
using CodeGenNew.Core.Quoting;
using CodeGenNew.Core.Web;

namespace CodeGenNew.Core.Catalog;

/// <summary> The Angular own screen of a product (<see cref="CatalogViewPlan"/>): the same page as <see cref="CatalogViewReact"/>, a standalone component routed at <c>&lt;screen&gt;/p/...</c>. </summary>
public static class CatalogViewAngular
{
    public static string Class(CatalogViewPlan plan) => ScreenNames.BaseName(plan.Table.TableName) + "ViewComponent";

    public static string Stem(CatalogViewPlan plan) => ScreenNames.Stem(plan.Table.TableName) + "-view";

    public static string Component(CatalogViewPlan plan, string servicesPath)
    {
        string service = AngularNames.ServiceClass(plan.Table.TableName), file = AngularNames.ServiceFile(plan.Table.TableName);
        var o = new List<string>
        {
            "import { ChangeDetectionStrategy, Component, OnInit } from '@angular/core';",
            "import { CommonModule } from '@angular/common';",
        };
        if (plan.Cart)
            o.Add("import { FormsModule } from '@angular/forms';");
        o.Add("import { ActivatedRoute } from '@angular/router';");
        o.Add($"import {{ {service} }} from '{servicesPath}/{file}';");
        if (plan.Price is { } price)
            o.Add($"import {{ {price.ServiceClass} }} from '{servicesPath}/{price.ServiceFile}';");
        if (plan.Cart)
        {
            o.Add("import { AddToCartButtonComponent } from '../add-to-cart-bar/add-to-cart-button.component';");
            o.Add($"import {{ rememberQuantity, rememberedQuantity }} from '{servicesPath}/shopping-cart.service';");
        }
        if (plan.QuotePath is not null)
            o.Add(CatalogHomeExtrasAngular.Import(QuoteRequestScreens.AngularClass, QuoteRequestScreens.AngularStem));
        if (plan.Picks)
            o.Add(CatalogHomeExtrasAngular.Import(CatalogHomeExtrasAngular.PicksClass, CatalogHomeExtrasAngular.PicksStem));
        if (plan.PageStrips)
            o.Add(CatalogHomeExtrasAngular.Import(CatalogHomeExtrasAngular.StripsClass, CatalogHomeExtrasAngular.StripsStem));
        o.Add("");
        o.Add($"type ViewAnswer = {CatalogPageScreens.Answer};");
        o.Add("");
        o.Add($"const viewedKey = 'recentlyViewed:/{plan.Route}';");
        o.Add("");
        o.Add("const readViewed = (): { id: number | string; label: string }[] => { try { return JSON.parse(window.localStorage.getItem(viewedKey) ?? '[]'); } catch { return []; } };");
        o.Add("");
        o.Add("@Component({");
        o.Add($"  selector: 'app-{Stem(plan)}',");
        o.Add("  changeDetection: ChangeDetectionStrategy.Default,   // plain properties change inside subscribe callbacks");
        o.Add("  standalone: true,");
        o.Add("  imports: [CommonModule" + (plan.Cart ? ", FormsModule, AddToCartButtonComponent" : "") + (plan.QuotePath is not null ? ", " + QuoteRequestScreens.AngularClass : "") + (plan.Picks ? ", " + CatalogHomeExtrasAngular.PicksClass : "") + (plan.PageStrips ? ", " + CatalogHomeExtrasAngular.StripsClass : "") + "],");
        o.Add("  template: `");
        o.Add($"<section aria-label=\"{CatalogPageScreens.PageLabel}\">");
        o.Add("  <p role=\"alert\" *ngIf=\"message\">{{ message }}</p>");
        o.Add("  <article *ngIf=\"answer\">");
        o.Add($"    <nav aria-label=\"{CatalogPageScreens.BreadcrumbLabel}\">{{{{ breadcrumb() }}}}</nav>");
        o.Add("    <h2>{{ answer.product.title }}</h2>");
        o.Add("    <ng-container *ngIf=\"answer.product.picture\"><img [src]=\"answer.product.picture\" [alt]=\"answer.product.title ?? ''\" /></ng-container>");
        o.Add("    <dl>");
        o.Add($"      <ng-container *ngIf=\"answer.product.maker\"><dt>{CatalogPageScreens.ManufacturerLabel}</dt><dd>{{{{ answer.product.maker }}}}</dd></ng-container>");
        o.Add($"      <ng-container *ngIf=\"answer.product.code\"><dt>{CatalogPageScreens.CodeLabel}</dt><dd>{{{{ answer.product.code }}}}</dd></ng-container>");
        o.Add($"      <ng-container *ngIf=\"answer.product.upc\"><dt>{CatalogPageScreens.UpcLabel}</dt><dd>{{{{ answer.product.upc }}}}</dd></ng-container>");
        o.Add("    </dl>");
        o.Add("    <p *ngIf=\"answer.product.detail\">{{ answer.product.detail }}</p>");
        if (plan.Price is not null)
            o.Add($"    <p role=\"status\" aria-label=\"{CatalogViewReact.PriceLabel}\">{{{{ price }}}}</p>");
        if (plan.Cart)
        {
            o.Add("    <p>");
            o.Add($"      <label>{CatalogViewReact.QuantityLabel} <input type=\"number\" min=\"1\" [ngModel]=\"quantity\" (ngModelChange)=\"changeQuantity($event)\" aria-label=\"{CatalogViewReact.QuantityLabel}\" /></label>");
            o.Add("      <app-add-to-cart-button [product]=\"numberOf(answer.product.id)\"></app-add-to-cart-button>");
            o.Add("    </p>");
        }
        if (plan.QuotePath is not null)
            o.Add($"    <app-{QuoteRequestScreens.AngularStem} [product]=\"productText()\" [productKey]=\"answer.product.id\"></app-{QuoteRequestScreens.AngularStem}>");
        o.Add($"    <section *ngIf=\"answer.documents.length > 0\" aria-label=\"{CatalogViewReact.DocumentsLabel}\">");
        o.Add($"      <h3>{CatalogViewReact.DocumentsHeading}</h3>");
        o.Add("      <ul>");
        o.Add("        <li *ngFor=\"let document of answer.documents\"><a *ngIf=\"safeLink(document.url)\" [href]=\"safeLink(document.url)\" target=\"_blank\" rel=\"noreferrer\">{{ documentText(document) }}</a><span *ngIf=\"!safeLink(document.url)\">{{ documentText(document) }}</span></li>");
        o.Add("      </ul>");
        o.Add("    </section>");
        o.Add($"    <table *ngIf=\"answer.attributes.length > 0\" aria-label=\"{CatalogPageScreens.SpecificationsLabel}\">");
        o.Add("      <tbody>");
        o.Add("        <tr *ngFor=\"let spec of answer.attributes\"><th scope=\"row\">{{ spec.name }}</th><td>{{ spec.values.join(', ') }}</td></tr>");
        o.Add("      </tbody>");
        o.Add("    </table>");
        o.Add("  </article>");
        o.Add($"  <section *ngIf=\"recentlyViewed.length > 0\" aria-label=\"{CatalogPageScreens.RecentlyViewedLabel}\">");
        o.Add($"    <h3>{CatalogPageScreens.RecentlyViewedLabel}</h3>");
        o.Add("    <ul><li *ngFor=\"let entry of recentlyViewed\"><button type=\"button\" (click)=\"open(entry.id)\">{{ entry.label }}</button></li></ul>");
        o.Add("  </section>");
        if (plan.Picks)
            o.Add($"  <app-{CatalogHomeExtrasAngular.PicksStem}></app-{CatalogHomeExtrasAngular.PicksStem}>");
        if (plan.PageStrips)
            o.Add($"  <app-{CatalogHomeExtrasAngular.StripsStem}></app-{CatalogHomeExtrasAngular.StripsStem}>");
        o.Add("</section>");
        o.Add("`");
        o.Add("})");
        o.Add($"export class {Class(plan)} implements OnInit {{");
        o.Add("  answer: ViewAnswer | null = null;");
        o.Add("  message = '';");
        o.Add("  recentlyViewed = readViewed();");
        if (plan.Price is not null)
            o.Add("  price = '';");
        if (plan.Cart)
            o.Add("  quantity = String(rememberedQuantity());");
        o.Add("");
        o.Add($"  constructor(private route: ActivatedRoute, private service: {service}{(plan.Price is { } p ? $", private prices: {p.ServiceClass}" : "")}) {{ }}");
        o.Add("");
        o.Add("  ngOnInit(): void {");
        o.Add("    const params = this.route.snapshot.paramMap;");
        if (plan.ByNumber)
        {
            o.Add("    const manufacturer = params.get('manufacturer');");
            o.Add("    const value = params.get('number');");
            o.Add("    const id = params.get('id');");
            o.Add("    if (manufacturer && value) {");
            o.Add($"      this.service.{ManufacturerNumberScreens.Method}(value, manufacturer).subscribe({{");
            o.Add("        next: (rows) => {");
            o.Add("          const same = (a: string, b: string) => a.toLowerCase() === b.toLowerCase();");
            o.Add($"          const found = rows.find((row) => same(row.{plan.MakerJson}, manufacturer) && same(row.{plan.NumberJson}, value)) ?? (rows.length === 1 ? rows[0] : undefined);");
            o.Add($"          if (!found) {{ this.message = '{CatalogViewReact.UnknownText}'; return; }}");
            o.Add($"          this.open(found.{plan.KeyJson}!);");
            o.Add("        },");
            o.Add($"        error: () => {{ this.message = '{CatalogPageScreens.FailedText}'; }}");
            o.Add("      });");
            o.Add("    } else if (id) {");
            o.Add("      this.open(id);");
            o.Add("    }");
        }
        else
        {
            o.Add("    const id = params.get('id');");
            o.Add("    if (id) { this.open(id); }");
        }
        o.Add("  }");
        o.Add("");
        o.Add("  open(key: number | string): void {");
        o.Add("    this.service.catalogPage(key).subscribe({");
        o.Add("      next: (found) => {");
        o.Add("        this.answer = found;");
        o.Add("        this.message = '';");
        if (plan.Price is not null)
            o.Add("        this.showPrice();");
        o.Add("        const label = [found.product.code, found.product.title].filter(Boolean).join(' - ');");
        o.Add("        this.recentlyViewed = [{ id: key, label }, ...readViewed().filter((entry) => entry.id !== key)].slice(0, 8);");
        o.Add("        try { window.localStorage.setItem(viewedKey, JSON.stringify(this.recentlyViewed)); } catch { /* storage is not available */ }");
        o.Add("      },");
        o.Add($"      error: () => {{ this.message = '{CatalogPageScreens.FailedText}'; }}");
        o.Add("    });");
        o.Add("  }");
        o.Add("");
        if (plan.Price is { } cost)
        {
            o.Add("  showPrice(): void {");
            o.Add("    if (!this.answer) { return; }");
            o.Add($"    this.prices.priceOn(String(this.answer.product.id), '{cost.Currency}', {(plan.Cart ? "this.quantity || '1'" : "'1'")}).subscribe({{");
            o.Add($"      next: (row) => {{ this.price = `${{row.{cost.PriceJson}}} {cost.Currency}`; }},");
            o.Add($"      error: () => {{ this.price = '{cost.Text.Replace("'", "\'")}'; }}");
            o.Add("    });");
            o.Add("  }");
            o.Add("");
        }
        o.Add("  breadcrumb(): string {");
        o.Add("    return this.answer?.trail.map((step) => step.name).join(' / ') ?? '';");
        o.Add("  }");
        o.Add("");
        o.Add("  /** A link to a document is shown only when it is a web address or a path on this site. */");
        o.Add("  safeLink(url: string | null): string | null {");
        o.Add("    return url && /^(https?:\\/\\/|\\/)/i.test(url) ? url : null;");
        o.Add("  }");
        o.Add("");
        if (plan.QuotePath is not null)
        {
            o.Add("  productText(): string {");
            o.Add("    return [this.answer?.product.code, this.answer?.product.title].filter(Boolean).join(' - ');");
            o.Add("  }");
            o.Add("");
        }
        o.Add("  documentText(document: { kind: string | null; name: string | null }): string {");
        o.Add("    return [document.kind, document.name].filter(Boolean).join(': ');");
        o.Add("  }");
        if (plan.Cart)
        {
            o.Add("");
            o.Add("  numberOf(id: number | string): number {");
            o.Add("    return Number(id);");
            o.Add("  }");
            o.Add("");
            o.Add("  changeQuantity(value: string | number): void {");
            o.Add("    this.quantity = String(value);");
            o.Add("    rememberQuantity(this.quantity);");
            if (plan.Price is not null)
                o.Add("    this.showPrice();");
            o.Add("  }");
        }
        o.Add("}");
        return string.Join("\n", o) + "\n";
    }

    public static string Spec(CatalogViewPlan plan)
    {
        string name = Class(plan);
        string paramsText = plan.ByNumber ? "{ manufacturer: 'SWR', number: 'NM-B-14/2' }" : "{ id: '1' }";
        var o = new List<string>
        {
            "import { TestBed } from '@angular/core/testing';",
            "import { provideHttpClient } from '@angular/common/http';",
            "import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';",
            "import { ActivatedRoute, convertToParamMap, provideRouter } from '@angular/router';",
            "",
            $"import {{ {name} }} from './{Stem(plan)}.component';",
            "",
            $"describe('{name}', () => {{",
            "  afterEach(() => localStorage.clear());",
            "",
            "  it('shows the page of the product the address names', async () => {",
            $"    await TestBed.configureTestingModule({{ imports: [{name}], providers: [provideHttpClient(), provideHttpClientTesting(), provideRouter([]), {{ provide: ActivatedRoute, useValue: {{ snapshot: {{ paramMap: convertToParamMap({paramsText}) }} }} }}] }}).compileComponents();",
            $"    const fixture = TestBed.createComponent({name});",
            "    const http = TestBed.inject(HttpTestingController);",
            "    fixture.detectChanges();",
        };
        if (plan.ByNumber)
            o.Add($"    http.expectOne((r) => r.url.includes('/{ManufacturerNumberPlan.FindRoute}?')).flush([{{ {plan.KeyJson}: 1, {plan.MakerJson}: 'SWR', {plan.NumberJson}: 'NM-B-14/2' }}]);");
        o.Add($"    http.expectOne((r) => r.url.endsWith('/1/{CatalogPlan.PageRoute}')).flush({CatalogViewReact.TestAnswer});");
        if (plan.Price is { } testPrice)
            o.Add($"    http.expectOne((r) => r.url.includes('/{Price.PriceScreens.RouteName}?')).flush({{ {testPrice.PriceJson}: 4.5 }});");
        o.Add("    fixture.detectChanges();");
        o.Add("    const text = (fixture.nativeElement as HTMLElement).textContent ?? '';");
        o.Add($"    expect(text).toContain('{CatalogPageScreens.TestDetail}');");
        if (plan.Price is { } shown)
            o.Add($"    expect(text).toContain('4.5 {shown.Currency}');");
        o.Add($"    expect(text).toContain('{CatalogPageScreens.TestValue}');");
        o.Add($"    expect(text).toContain('{CatalogPageScreens.TestTrail}');");
        o.Add("    expect(text).toContain('Spec Sheet: Data sheet');");
        o.Add("    expect(fixture.componentInstance.safeLink('javascript:alert(1)')).toBeNull();");
        o.Add("    expect(fixture.nativeElement.querySelectorAll('a').length).toBe(1);");
        o.Add($"    expect(text).toContain('{CatalogPageScreens.RecentlyViewedLabel}');");
        if (plan.QuotePath is not null)
            o.Add($"    expect(text).toContain('{QuoteRequestWords.Title}');");
        if (plan.Price is { } follows && plan.Cart)
        {
            o.Add("    fixture.componentInstance.changeQuantity('5');");
            o.Add($"    http.expectOne((r) => r.url.includes('/{Price.PriceScreens.RouteName}?') && r.url.includes('quantity=5')).flush({{ {follows.PriceJson}: 4 }});");
            o.Add("    fixture.detectChanges();");
            o.Add($"    expect(((fixture.nativeElement as HTMLElement).textContent ?? '')).toContain('4 {follows.Currency}');");
        }
        o.Add("  });");
        o.Add("});");
        return string.Join("\n", o) + "\n";
    }
}
