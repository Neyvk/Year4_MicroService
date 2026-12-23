# КТ-2. План декомпозиции монолитного приложения eShopOnWeb

## 1. Цель работы

Разработать план постепенного выделения микросервисов из монолитного приложения интернет-магазина eShopOnWeb, тк у меня нет достаточно большого монолитного приложения.

## 2. Анализ монолита

### Функциональные требования

- пользователь просматривает каталог товаров, типов и брендов;
- пользователь регистрируется и входит в систему;
- пользователь добавляет товары в корзину;
- пользователь оформляет заказ;
- пользователь просматривает свои заказы;
- администратор создаёт, изменяет и удаляет товары каталога;
- система проверяет доступ и возвращает данные через web-интерфейс и Public API.

### Найденные основные модули

| Модуль | Что найдено в исходном проекте | Ответственность |
|---|---|---|
| Каталог | `CatalogItem`, `CatalogBrand`, `CatalogType`, catalog endpoints | товары, бренды, типы, фильтрация и управление каталогом |
| Корзина | `Basket`, `BasketItem`, `BasketService`, Basket pages | текущая корзина пользователя и её позиции |
| Заказы | `Order`, `OrderItem`, `OrderService`, `OrderController` | оформление и просмотр заказов |
| Пользователи | Identity pages, `Buyer`, `AuthenticateEndpoint` | регистрация, вход, claims и профиль покупателя |
| Администрирование | `Web/Pages/Admin`, catalog management endpoints | изменение каталога сотрудником |
| Общие компоненты | `ApplicationCore`, `Infrastructure`, `PublicApi` | общие контракты, EF Core, репозитории и HTTP API |

## 3. Микросервисы

### Catalog Service

Хранит товары, бренды и типы. Предоставляет операции просмотра каталога для магазина и операции изменения для администратора.

Примеры REST:

- `GET /api/catalog/items?typeId=1&brandId=2&page=1`;
- `GET /api/catalog/items/{id}`;
- `POST /api/catalog/items`;
- `PUT /api/catalog/items/{id}`;
- `DELETE /api/catalog/items/{id}`.

Собственная база: `CatalogDb`.

### Basket Service

Хранит корзины и позиции корзин. Получает идентификатор пользователя из JWT. При добавлении товара проверяет существование товара через Catalog Service.

Примеры REST:

- `GET /api/baskets/{buyerId}`;
- `POST /api/baskets/{buyerId}/items`;
- `DELETE /api/baskets/{buyerId}/items/{itemId}`;
- `DELETE /api/baskets/{buyerId}`.

Собственная база: `BasketDb` или Redis для активных корзин.

### Ordering Service

Создаёт заказ из корзины и хранит историю заказов. Он является владельцем сущностей заказа и не должен читать таблицы `Basket` напрямую.

Примеры REST:

- `POST /api/orders`;
- `GET /api/orders/my`;
- `GET /api/orders/{id}`.

Собственная база: `OrderingDb`.

Для синхронной проверки состава заказа используется REST. Для событий `OrderCreated` и `OrderPaid` можно использовать брокер сообщений; gRPC целесообразно добавить для внутреннего быстрого запроса каталога или проверки доступности товара.

### Identity Service

Отвечает за регистрацию, вход, JWT/claims и роли `Customer` и `Admin`. Остальные сервисы проверяют токен самостоятельно по общему OpenID Connect/JWT-публичному ключу.

Примеры REST:

- `POST /api/auth/register`;
- `POST /api/auth/login`;
- `GET /api/users/me`.

Собственная база: `IdentityDb`.

### Admin/BFF API

На первом этапе остаётся частью монолита и предоставляет единый внешний API для web-интерфейса. После выделения сервисов BFF маршрутизирует запросы в Catalog, Basket и Ordering Service. Это позволяет не менять интерфейс пользователя при переносе модулей.

## 4. Границы данных

Каждый микросервис владеет только своей базой и изменяет её через собственный код. Общие идентификаторы (`UserId`, `CatalogItemId`, `OrderId`) передаются как значения, но таблицы и внешние ключи между базами не создаются.

Связи между данными:

- `BasketItem.CatalogItemId` — идентификатор товара, проверяемый через Catalog Service;
- `OrderItem.CatalogItemId` — снимок товара в момент оформления, чтобы история заказа не зависела от будущего изменения каталога;
- `Order.BuyerId` — идентификатор пользователя из Identity Service;
- `OrderCreated` содержит `OrderId`, `BuyerId` и итоговую сумму.

## 5. Взаимодействие

1. Клиент отправляетчсчв запрос в API Gateway/BFF.
2. BFF проверяет JWT и направляет запрос в нужный сервис.
3. Сервис работает только со своей базой.
4. Для простых запросов используется REST/JSON.
5. Для внутреннего высокочастотного запроса проверки товара можно использовать gRPC.

## 6. Архитектурная диаграмма

```mermaid
flowchart LR
    User[Покупатель или администратор]
    BFF[API Gateway / BFF<br/>единая точка входа]
    Catalog[Catalog Service<br/>REST]
    Basket[Basket Service<br/>REST]
    Ordering[Ordering Service<br/>REST + события]
    Identity[Identity Service<br/>JWT / REST]
    CatalogDb[(CatalogDb)]
    BasketDb[(BasketDb или Redis)]
    OrderingDb[(OrderingDb)]
    IdentityDb[(IdentityDb)]
    Broker[[Message Broker<br/>OrderCreated / BasketCleared]]

    User --> BFF
    BFF --> Catalog
    BFF --> Basket
    BFF --> Ordering
    BFF --> Identity
    Catalog --> CatalogDb
    Basket --> BasketDb
    Ordering --> OrderingDb
    Identity --> IdentityDb
    Basket -. проверка товара REST .-> Catalog
    Ordering -. данные корзины REST .-> Basket
    Ordering --> Broker
    Broker -. события .-> Basket
```
