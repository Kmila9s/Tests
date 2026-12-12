-- Ejerce: arbitro de prioridad fija de 4 solicitantes con concesion registrada one-hot que se mantiene mientras el dueno siga solicitando (if/elsif).
library ieee;
use ieee.std_logic_1164.all;

entity pr_arbiter4 is
  port (
    clk   : in  std_logic;
    rst   : in  std_logic;
    req   : in  std_logic_vector(3 downto 0);
    grant : out std_logic_vector(3 downto 0)
  );
end entity pr_arbiter4;

architecture rtl of pr_arbiter4 is
  signal g : std_logic_vector(3 downto 0) := (others => '0');
begin
  process (clk)
  begin
    if rising_edge(clk) then
      if rst = '1' then
        g <= (others => '0');
      elsif (g and req) /= "0000" then
        g <= g;
      elsif req(0) = '1' then
        g <= "0001";
      elsif req(1) = '1' then
        g <= "0010";
      elsif req(2) = '1' then
        g <= "0100";
      elsif req(3) = '1' then
        g <= "1000";
      else
        g <= "0000";
      end if;
    end if;
  end process;

  grant <= g;
end architecture rtl;
