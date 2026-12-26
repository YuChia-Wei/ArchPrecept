export default {
  iconLinks: [
    { icon: 'github', href: 'https://github.com/YuChia-Wei/ArchPrecept', title: 'GitHub' }
  ],
  start() {
    const menu = document.querySelector('[aria-controls="navpanel"]')
    menu?.setAttribute('aria-label', '切換網站導覽')
    menu?.querySelector('i')?.classList.replace('bi-three-dots', 'bi-list')
    document.querySelector('#search-query')?.setAttribute('aria-label', '搜尋文件')
    document.querySelector('#logo')?.setAttribute('alt', '')
    document.querySelector('a[title="GitHub"]')?.setAttribute('aria-label', 'GitHub')

    // DocFX hides the right rail on narrow screens. Offer its top-level sections inline.
    const headings = document.querySelectorAll('article h2[id]')
    if (!document.querySelector('#affix') || headings.length < 2) return
    const outline = document.createElement('details')
    outline.className = 'page-outline'
    const summary = document.createElement('summary')
    summary.textContent = '本頁目錄'
    outline.append(summary)
    for (const heading of headings) {
      const link = document.createElement('a')
      link.textContent = heading.textContent.trim()
      link.href = '#' + heading.id
      link.addEventListener('click', () => { outline.open = false })
      outline.append(link)
    }
    document.querySelector('article h1')?.after(outline)
  }
}
