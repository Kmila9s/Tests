-- v3.2.7 L3 (own design, MIT): an integer-counting idiom of the corpus (cat8 76_ProgramCounter's add_bv, cat9 86_ClockManager's to_bv).
library ieee; use ieee.std_logic_1164.all;
entity fa is port (a, b, cin : in bit; s, cout : out bit); end;
architecture rtl of fa is begin
  process (a, b, cin)
    variable sum : integer;
  begin
    sum := 0;
    if a = '1' then sum := sum + 1; end if;
    if b = '1' then sum := sum + 1; end if;
    if cin = '1' then sum := sum + 1; end if;
    if sum >= 2 then cout <= '1'; else cout <= '0'; end if;
    if (sum mod 2) = 1 then s <= '1'; else s <= '0'; end if;
  end process;
end;
