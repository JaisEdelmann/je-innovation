namespace JeInnovation.Web.Site.Seeding;

/// <summary>
///     The schema's names in one place: document type aliases, the element types behind the blocks'
///     repeating rows, the data type names the seeder creates, and the handful of property aliases
///     that code outside a single partial has to agree on.
///     <para>
///         Aliases are English, captions are Danish - the rule for the whole repo.
///     </para>
/// </summary>
public static class SiteSchema
{
    /// <summary>Document types that have a template and appear in the content tree.</summary>
    public static class DocTypes
    {
        public const string Home = "home";
        public const string Page = "page";
        public const string NotFoundPage = "notFoundPage";

        /// <summary>The folder under Forside whose pages are linked at the bottom of the footer.</summary>
        public const string FooterLinks = "footerLinks";

        /// <summary>
        ///     The "Henvendelser" folder under Forside that holds what the contact form received. No
        ///     template, never published (see <see cref="Contact.InquiryPublishingGuard" />).
        /// </summary>
        public const string Inquiries = "inquiries";

        /// <summary>One message from the contact form. Saved, never published, read-only fields.</summary>
        public const string Inquiry = "inquiry";
    }

    /// <summary>
    ///     Document types that hold what visitors send and must never be shown on the site: not in a
    ///     menu, the sitemap, llms.txt or anything else generated from the tree. Every list of
    ///     "never show this" in the repo includes them, and a test keeps it that way.
    /// </summary>
    public static readonly IReadOnlyList<string> PrivateDocTypes = [DocTypes.Inquiries, DocTypes.Inquiry];

    /// <summary>The fields of an <see cref="DocTypes.Inquiry" />.</summary>
    public static class InquiryProps
    {
        public const string Name = "inquiryName";
        public const string Company = "inquiryCompany";
        public const string Email = "inquiryEmail";
        public const string Phone = "inquiryPhone";
        public const string Message = "inquiryMessage";
        public const string ReceivedAt = "inquiryReceivedAt";
    }

    /// <summary>Compositions shared by the templated document types.</summary>
    public static class Compositions
    {
        public const string Seo = "seoComposition";
        public const string Navigation = "navigationComposition";
    }

    /// <summary>The settings element type attached to every block in the page Block List.</summary>
    public const string BlockSettingsAlias = "blockSettings";

    /// <summary>Element types used for the repeating rows inside blocks.</summary>
    public static class Rows
    {
        public const string Button = "buttonRow";
        public const string Bullet = "bulletRow";
        public const string Card = "cardRow";
        public const string Review = "reviewRow";
        public const string Gallery = "galleryRow";
        public const string Timeline = "timelineRow";
        public const string Value = "valueRow";
        public const string Faq = "faqRow";
        public const string Anchor = "anchorRow";
        public const string Fact = "factRow";
        public const string Price = "priceRow";
    }

    /// <summary>
    ///     Property aliases that more than one file has to agree on. A block's own fields are named
    ///     in its element type and read only by its own partial, so they are not listed here.
    /// </summary>
    public static class Props
    {
        /// <summary>The page Block List, on home, page and notFoundPage.</summary>
        public const string Blocks = "blocks";

        /// <summary>Keeps a page out of the generated menus.</summary>
        public const string HideFromNavigation = "hideFromNavigation";

        /// <summary>Shows the cards of the page's first Kortgitter as a mega-menu under its menu item.</summary>
        public const string ShowMegaMenu = "showMegaMenu";

        /// <summary>The page shown as the dark card on the right of that mega-menu.</summary>
        public const string MenuFeature = "menuFeature";

        /// <summary>The link text on the dark card, e.g. "Læs om platformen".</summary>
        public const string MenuFeatureText = "menuFeatureText";

        // ---- the block settings model ----
        public const string Label = "label";

        /// <summary>
        ///     Inverted on purpose: an unchecked box means the thin rule IS drawn, which is the
        ///     design. Umbraco has no reliable per-property default, so the default must be "off".
        /// </summary>
        public const string HideRule = "hideRule";

        /// <summary>
        ///     Retired: labels used to be numbered ("01 — Ydelser") with this box to opt out. Labels
        ///     are now shown as written, and the seeder removes the field from an install that has it.
        /// </summary>
        public const string HideNumber = "hideNumber";

        /// <summary>
        ///     Retired: the dropdown of four seasonal schemes (mint, sand, karamel, dueblaa). The editor
        ///     now picks the colours at the top of the "Udseende" tab, and the seeder removes the dropdown.
        /// </summary>
        public const string ColorScheme = "colorScheme";

        public const string Background = "background";
        public const string AnchorId = "anchorId";

        // ---- the SEO composition ----
        public const string MetaTitle = "metaTitle";
        public const string MetaDescription = "metaDescription";
        public const string ShareImage = "shareImage";
        public const string CanonicalUrl = "canonicalUrl";
        public const string KeyFacts = "keyFacts";
        public const string HideFromSearch = "hideFromSearch";
    }

    /// <summary>Data type names the seeder creates. Danish, because editors see them.</summary>
    public static class DataTypeNames
    {
        public const string PageBlocks = "Sidens blokke";
        public const string Color = "Farvevælger";
        public const string HeadingLevel = "Overskriftsniveau";
        public const string Background = "Blokbaggrund";
        public const string HeroMedia = "Hero-medie";
        public const string HeroHeight = "Hero-højde";
        public const string ImagePosition = "Billedplacering";
        public const string ButtonStyle = "Knapstil";
        public const string GalleryVariant = "Citatfarve";
        public const string CtaStyle = "Opfordringens form";
        public const string SeoTitle = "SEO-titel";
        public const string SideLinks = "Links i højre side";
        public const string SeoDescription = "SEO-beskrivelse";
        public const string Link = "Link";
        public const string Illustration = "Illustration";
        public const string CardLayout = "Kortlayout";
        public const string TimelineLayout = "Tidslinjens form";

        /// <summary>A read-only field for long text: the message of a henvendelse.</summary>
        public const string LongLabel = "Skrivebeskyttet tekst";

        public static string RowsOf(string rowAlias) => $"Rækker: {rowAlias}";
    }
}
