-- v3.2.7 L5 (own design, MIT): a 16-bit shift left by an amount known only while running, registered.
library ieee; use ieee.std_logic_1164.all; use ieee.numeric_std.all;
entity shl16 is port (clk : in std_logic; x : in unsigned(15 downto 0); n : in unsigned(3 downto 0); y : out unsigned(15 downto 0)); end;
architecture rtl of shl16 is begin
  process (clk) begin
    if rising_edge(clk) then y <= shift_left(x, to_integer(n)); end if;
  end process;
end;
