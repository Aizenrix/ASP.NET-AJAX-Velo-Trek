"use strict";

SwaggerUIBundle({
    dom_id: "#swagger-ui",
    urls: [
        { url: "/swagger/v1/swagger.json", name: "ВелоТрекер v1" },
        { url: "/swagger/v2/swagger.json", name: "ВелоТрекер v2" }
    ],
    presets: [SwaggerUIBundle.presets.apis, SwaggerUIStandalonePreset],
    layout: "StandaloneLayout",
    validatorUrl: null,
    requestInterceptor: request => {
        if (new URL(request.url, window.location.origin).origin !== window.location.origin) {
            throw new Error("Запросы из Swagger разрешены только к ВелоТрекеру.");
        }
        return request;
    }
});
