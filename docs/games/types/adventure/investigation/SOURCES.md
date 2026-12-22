# HCM sources and credits

HCM is a fan game. It is not made by, endorsed by or affiliated with the
[HomeComputerMuseum](https://www.homecomputermuseum.nl/en/) in Helmond. The museum's English website
supplied the era-gallery concept, the list of exhibits and the pictures that were reduced into the game's
artwork. Photo and logo credit belongs to the museum and the respective rights holders. A reuse licence for
the originals was not identified, so the repository carries only heavily reduced derived pictures (128 x 72 pixels,
at most 256 colours) and never the original photographs or page text.

## What is original

The story, the people (Jo, Sam, Lee, Mira, Ines, Ruud, Noor), the rooms, the clue texts, the media icons and
the theme music are original. The exhibit facts (year, processor, memory, media, ports) are short notes written in
our own words after reading the museum's exhibit pages.

## Photographs behind the artwork

`tools/HcmArt/hcm-art-catalog.json` lists the 23 pictures, the museum photo each is derived from and how it is
cropped. The tool reads the photographs from a local, git-ignored cache and writes `hcm_art.cmsprites`
(the master art, one 256-colour palette) plus the per-target conversions at build time.

| Picture | Subject | Original photo |
|---|---|---|
| `gallery70` | 1970s room | <https://www.homecomputermuseum.nl/wp-content/uploads/home-computer-museum_jaren-70_ruimte.jpg> |
| `gallery80` | 1980s room | <https://www.homecomputermuseum.nl/wp-content/uploads/home-computer-museum_jaren-80_ruimte.jpg> |
| `gallery90` | arcade and console room | <https://www.homecomputermuseum.nl/wp-content/uploads/home-computer-museum_arcade_ruimte.jpg> |
| `shop` | iMac G3 in the museum photo style | <https://www.homecomputermuseum.nl/wp-content/uploads/2020/05/apple-imac_home-computer-museum_helmond-600x505.png> |
| `library` | Commodore PET 2001 | <https://www.homecomputermuseum.nl/wp-content/uploads/2018/08/Commodore-PET-2001-3-510x600.jpg> |
| `repair` | Retro Computer Repair Center badge | <https://www.homecomputermuseum.nl/wp-content/uploads/2020/07/retro-repair-center-1600x1600.png> |
| `cafe` | 1980s corner with chairs | <https://www.homecomputermuseum.nl/wp-content/uploads/80s_era_home-computer-museum_helmond.jpg> |
| `title` | TRS-80 Model I | <https://www.homecomputermuseum.nl/wp-content/uploads/tandy-trs-80-1_home-computer-museum_helmond-600x450.png> |
| `apple2` | Apple II | <https://www.homecomputermuseum.nl/wp-content/uploads/2018/11/Apple-__-600x568.jpg> |
| `ibm5110` | IBM 5110 | <https://www.homecomputermuseum.nl/wp-content/uploads/2021/02/IBM-5110-600x338.jpg> |
| `atari800` | Atari 800 | <https://www.homecomputermuseum.nl/wp-content/uploads/2019/07/Atari-800-600x310.jpg> |
| `c64` | Commodore 64 | <https://www.homecomputermuseum.nl/wp-content/uploads/2018/07/C64-Top-2-1200x754.jpg> |
| `spectrum` | ZX Spectrum | <https://www.homecomputermuseum.nl/wp-content/uploads/2018/09/Spectrum-Top-600x427.jpg> |
| `osborne` | Osborne 1 | <https://www.homecomputermuseum.nl/wp-content/uploads/2018/09/osborne-1-front-3-600x597.png> |
| `amiga1200` | Amiga 1200 | <https://www.homecomputermuseum.nl/wp-content/uploads/2018/09/A1200-Top-1200x791.jpg> |
| `imac` | iMac G3 | <https://www.homecomputermuseum.nl/wp-content/uploads/2023/03/Imac-Bondi-Blue-schuin-1-1-600x600.jpg> |
| `cd32` | Amiga CD32 | <https://www.homecomputermuseum.nl/wp-content/uploads/2019/02/CD32-Top-600x414.jpg> |
| `cassette` | Commodore Datassette | <https://www.homecomputermuseum.nl/wp-content/uploads/2020/03/Datasette-1200x818.jpg> |
| `cartridge` | Atari 7800 cartridge slot | <https://www.homecomputermuseum.nl/wp-content/uploads/2020/04/Atari-7800-600x431.jpg> |
| `floppy8` | IBM 5120 with 8-inch drives | <https://www.homecomputermuseum.nl/wp-content/uploads/2018/09/20200717_134512.new_-450x600.jpg> |
| `floppy525` | Commodore 1541 drive | <https://www.homecomputermuseum.nl/wp-content/uploads/2020/03/1541-Front-600x350.jpg> |
| `floppy35` | Apple 3.5-inch drive | <https://www.homecomputermuseum.nl/wp-content/uploads/2022/01/Apple-3.5-Drive-A9M0106-600x479.jpg> |
| `cdrom` | Philips CD-ROM drive | <https://www.homecomputermuseum.nl/wp-content/uploads/2021/10/Philips-CD-Front-1200x505.jpg> |

Pages used for facts: the [English homepage](https://www.homecomputermuseum.nl/en/#intro), the
[collection catalogue](https://www.homecomputermuseum.nl/en/collectie/) and the exhibit pages for the
[Apple II](https://www.homecomputermuseum.nl/en/collectie/apple/apple-ii/),
[Commodore 64](https://www.homecomputermuseum.nl/en/collectie/commodore/commodore-64/),
[Commodore 1541-I disk drive](https://www.homecomputermuseum.nl/en/collectie/commodore/commodore-1541-i-disk-drive/),
[ZX Spectrum](https://www.homecomputermuseum.nl/en/collectie/sinclair/sinclair-zx-spectrum/),
[Amiga 1200](https://www.homecomputermuseum.nl/en/collectie/commodore/amiga-1200/),
[Apple iMac G3 Bondi Blue](https://www.homecomputermuseum.nl/en/collectie/apple/apple-imac-g3-bondi-blue/),
[Osborne 1](https://www.homecomputermuseum.nl/en/collectie/osborne/osborne-1/) and further exhibits for the
IBM 5110, the Atari 800 and the Amiga CD32.

## How the pictures are made

1. Fetch only English pages under `https://www.homecomputermuseum.nl/en/` and the photographs they show.
   Honour `robots.txt`, one request at a time with at least one second between requests, a descriptive
   User-Agent, and cache every file locally.
2. Run `hcm-art <catalog> <cache> <out.cmsprites>` (`tools/HcmArt`). It places each photo in a 128 x 72
   frame (cover crop for rooms, cut-out on the backdrop colour for objects), builds one shared 256-colour
   palette by median cut and writes the master art.
3. At project creation the IDE converts the master for the target: VGA keeps 256 colours, the Amiga snaps 32
   pens to 12 bits with error diffusion, the C64 reduces to multicolour cells, Macintosh, Hercules and CGA use
   ordered dithering and text builds use ASCII shading.

The scrape cache (`.hcm-scrape/`) holds fetched pages and photographs and is excluded from Git. Nothing in it
is committed.
