package com.denfense.server.controller;

import com.denfense.server.dto.DailyContentDtos;
import com.denfense.server.service.DailyContentService;
import lombok.RequiredArgsConstructor;
import org.springframework.web.bind.annotation.*;
import org.springframework.context.annotation.Profile;

@RestController
@RequiredArgsConstructor
@Profile("(local | dev | staging) & !prod & !production")
@RequestMapping("/api/daily-contents")
public class DailyContentController {
    private final DailyContentService service;
    private final com.denfense.server.auth.AccountAccess accounts;

    @GetMapping
    public DailyContentDtos.ProgressResponse getProgress(@RequestParam String username) {
        return service.getProgress(accounts.username(username));
    }

}
