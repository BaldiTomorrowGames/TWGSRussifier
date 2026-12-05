# TomorrowGames Baldi's Basics Plus Russifier

![Версия](https://img.shields.io/badge/Версия-1.6.0-blue)
![Статус разработки](https://img.shields.io/badge/Статус-100%25-yellow)
![Игра](https://img.shields.io/badge/Игра-Baldi's%20Basics%20Plus%200.14.7-green)

## 📝 Описание

Этот мод добавляет русский перевод для игры Baldi's Basics Plus

> ⚠️ **Внимание!** Мод может работать нестабильно и содержать ошибки!

## 🚀 Функционал

- ✅ Перевод интерфейса игры
- ✅ Перевод субтитров
- ✅ Локализация текстур (плакаты, спрайты и другие изображения)
- ✅ Озвучка на русском языке 

## 💿 Установка

1. Установите [BepInEx](https://github.com/BepInEx/BepInEx)
2. Установите [MTM101BaldAPI](https://gamebanana.com/mods/383711)
3. Установите [CyrillicPlus](https://gamebanana.com/mods/524258)
4. Скачайте последнюю версию мода со [страницы релизов](https://github.com/BaldiTomorrowGames/TWGSRussifier/releases)
5. Если вы обновляете мод со старой версии, сначала удалите папку `BALDI_Data\StreamingAssets\Modded\twgs.plus.russifier`
   (настройки мода в `BepInEx\config` при этом сохранятся)
6. Распакуйте содержимое архива в папку игры
7. Запустите игру

> ⚠️ **CyrillicPlus 1.3 или новее обязателен.** В шрифтах игры нет русских букв, их добавляет CyrillicPlus.
> Без CyrillicPlus мод не включает перевод: при запуске игра показывает страницу на английском, которая объясняет,
> чего не хватает, и дальше игра остаётся на английском. С CyrillicPlus старше 1.3 перевод работает, но плакаты
> получают более простые шрифты, в части жирного текста могут пропасть русские буквы, и при каждом запуске
> показывается предупреждение на русском: обновите CyrillicPlus.

## ⚙️ Требования

- [Baldi's Basics Plus](https://www.basicallygames.com/baldis-basics-plus) <sub><sup>(0.14.7)</sub></sup>
- [BepInEx](https://github.com/BepInEx/BepInEx/releases/latest) <sub><sup>(5.4.23.3+)</sub></sup>
- [MTM101BaldAPI](https://gamebanana.com/mods/383711) <sub><sup>(11.3.0.2+)</sub></sup>
- [CyrillicPlus](https://gamebanana.com/mods/524258) <sub><sup>(1.3+)</sub></sup>

## 🛠 Для разработчиков

Проект разрабатывается на C# с использованием кода игры, MTM101BMDE и BepInEx. Вклад в развитие проекта приветствуется!

## 💻 Компиляция

Для компиляции проекта вам потребуется:

1. Visual Studio 2022
2. .NET Standard 2.1

Необходимые библиотеки (есть в [релизе](https://github.com/BaldiTomorrowGames/TWGSRussifier/releases/tag/dependencies) и должны быть помещены в папку `Dependencies` в корне проекта):
- 0Harmony.dll
- Assembly-CSharp.dll
- BepInEx.dll
- BepInEx.Harmony.dll
- HarmonyXInterop.dll
- MTM101BaldAPI.dll
- Newtonsoft.Json.dll
- UnityEngine.dll
- UnityEngine.CoreModule.dll
- UnityEngine.UI.dll
- UnityEngine.TextRenderingModule.dll
- UnityEngine.AudioModule.dll
- UnityEngine.AssetBundleModule.dll
- UnityEngine.IMGUIModule.dll

## 📋 Известные проблемы

- Повторы Replay Studio сохраняют язык озвучки, с которым они были записаны. Повтор, записанный с русской озвучкой,
  без мода может идти без голосов, и наоборот. Смотрите повторы с тем же набором модов, с которым их записывали.

## 📜 Лицензия

Проект распространяется под лицензией MIT. Подробности в файле LICENSE.

---

*Этот мод не является официальным продуктом и не связан с разработчиками Baldi's Basics Plus.* 
